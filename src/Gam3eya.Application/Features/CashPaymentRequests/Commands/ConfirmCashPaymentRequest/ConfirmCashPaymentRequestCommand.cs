using System.Text.Json;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.CashPaymentRequests.Common;
using Gam3eya.Application.Features.CashPaymentRequests.Dtos;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Payments.Common;
using Gam3eya.Application.Features.Payments.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.CashPaymentRequests.Commands.ConfirmCashPaymentRequest
{
    public record ConfirmCashPaymentRequestCommand(Guid CashPaymentRequestId) : IRequest<CashPaymentRequestResponse>;

    public class ConfirmCashPaymentRequestCommandValidator : AbstractValidator<ConfirmCashPaymentRequestCommand>
    {
        public ConfirmCashPaymentRequestCommandValidator()
        {
            RuleFor(x => x.CashPaymentRequestId).NotEmpty().WithMessage("معرّف طلب الدفع مطلوب.");
        }
    }

    /// <summary>
    /// The step that actually moves money: turns a
    /// <see cref="CashPaymentRequestStatus.PendingConfirmation"/> claim into
    /// a real <see cref="Domain.Entities.Payment"/>, using the exact same
    /// allocation/Installment-update logic as
    /// <c>CreatePaymentCommandHandler</c> - the request's proposed split is
    /// re-validated against each installment's CURRENT remaining balance
    /// (not what it was when the request was submitted), since another
    /// payment could have landed on the same installment in the meantime.
    ///
    /// Deliberately restricted to Owner/Manager/Collector, and deliberately
    /// excludes the requester themselves even if they hold one of those
    /// roles - the entire point of this flow is a second person vouching
    /// that the cash was actually received, so confirming your own claim
    /// would defeat it.
    /// </summary>
    public class ConfirmCashPaymentRequestCommandHandler
        : IRequestHandler<ConfirmCashPaymentRequestCommand, CashPaymentRequestResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public ConfirmCashPaymentRequestCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<CashPaymentRequestResponse> Handle(
            ConfirmCashPaymentRequestCommand request,
            CancellationToken cancellationToken)
        {
            var confirmedByUserId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var cashRequest = await _unitOfWork.Repository<Domain.Entities.CashPaymentRequest>()
                .Query()
                .Include(r => r.Group)
                .Include(r => r.GroupMember).ThenInclude(m => m.User)
                .Include(r => r.RequestedByUser)
                .SingleOrDefaultAsync(r => r.Id == request.CashPaymentRequestId, cancellationToken)
                ?? throw new NotFoundException("CashPaymentRequest", request.CashPaymentRequestId);

            await EnsureCanConfirmAsync(cashRequest.GroupId, cancellationToken);

            if (cashRequest.RequestedByUserId == confirmedByUserId)
            {
                throw new ForbiddenException(
                    "لا يمكنك تأكيد طلب دفع كاش قدّمته أنت بنفسك - يجب أن يؤكده شخص آخر (مدير/محصّل) استلم الفلوس فعليًا.");
            }

            if (cashRequest.Status != CashPaymentRequestStatus.PendingConfirmation)
            {
                throw new ConflictException(
                    $"تم التعامل مع طلب الدفع هذا بالفعل (الحالة الحالية: {cashRequest.Status}).");
            }

            if (cashRequest.Group.Status is Status.Completed or Status.Cancelled)
            {
                throw new ConflictException($"لا يمكن تأكيد دفعات لجمعية في حالة '{cashRequest.Group.Status}'.");
            }

            var allocationItems = JsonSerializer.Deserialize<List<PaymentAllocationRequestItem>>(
                cashRequest.AllocationsJson) ?? [];

            var installmentIds = allocationItems.Select(a => a.InstallmentId).ToList();

            var installments = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query()
                .Include(i => i.GroupCycle)
                .Where(i => installmentIds.Contains(i.Id))
                .ToListAsync(cancellationToken);

            var installmentsById = installments.ToDictionary(i => i.Id);

            // Re-validate against CURRENT state - this is the whole reason
            // confirmation re-checks instead of trusting the numbers from
            // request time. If anything no longer lines up (paid off by
            // another route meanwhile, cancelled, etc.) this fails loudly
            // rather than silently overpaying/misallocating.
            foreach (var allocation in allocationItems)
            {
                if (!installmentsById.TryGetValue(allocation.InstallmentId, out var installment))
                {
                    throw new ConflictException(
                        $"القسط {allocation.InstallmentId} لم يعد موجودًا. لا يمكن تأكيد هذا الطلب - يرجى رفضه وطلب دفعة جديدة.");
                }

                if (installment.Status == InstallmentStatus.Cancelled)
                {
                    throw new ConflictException(
                        $"القسط {installment.Id} أصبح ملغى منذ تقديم الطلب. يرجى رفض هذا الطلب.");
                }

                if (allocation.Amount > installment.RemainingAmount)
                {
                    throw new ConflictException(
                        $"المتبقي على القسط {installment.Id} تغيّر منذ تقديم الطلب " +
                        $"(المطلوب توزيعه {allocation.Amount}, المتبقي فعليًا {installment.RemainingAmount}). " +
                        "يرجى رفض هذا الطلب وتقديم طلب جديد بالقيمة الصحيحة.");
                }
            }

            var payment = new Domain.Entities.Payment
            {
                GroupId = cashRequest.GroupId,
                GroupMemberId = cashRequest.GroupMemberId,
                Amount = cashRequest.Amount,
                PaymentDate = DateTime.UtcNow,
                PaymentMethod = PaymentMethod.Cash,
                ReferenceNumber = null,
                Notes = cashRequest.Notes,
                RecordedByUserId = confirmedByUserId,
            };

            await _unitOfWork.Repository<Domain.Entities.Payment>().AddAsync(payment, cancellationToken);

            var utcNow = DateTime.UtcNow;

            foreach (var allocation in allocationItems)
            {
                var installment = installmentsById[allocation.InstallmentId];

                var paymentAllocation = new Domain.Entities.PaymentAllocation
                {
                    Payment = payment,
                    InstallmentId = installment.Id,
                    AllocatedAmount = allocation.Amount,
                };

                await _unitOfWork.Repository<Domain.Entities.PaymentAllocation>()
                    .AddAsync(paymentAllocation, cancellationToken);

                installment.PaidAmount += allocation.Amount;
                InstallmentStatusCalculator.Recalculate(installment, utcNow);
                _unitOfWork.Repository<Domain.Entities.Installment>().Update(installment);
            }

            cashRequest.Status = CashPaymentRequestStatus.Confirmed;
            cashRequest.ConfirmedByUserId = confirmedByUserId;
            cashRequest.ConfirmedAt = utcNow;
            cashRequest.PaymentId = payment.Id;
            // Not Included in the query above (it's always null before
            // confirmation) - load it now so the response returned from
            // this very call shows the confirmer's name instead of null.
            cashRequest.ConfirmedByUser = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(confirmedByUserId, cancellationToken);

            _unitOfWork.Repository<Domain.Entities.CashPaymentRequest>().Update(cashRequest);

            await CashPaymentRequestAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "CashPaymentConfirmed",
                cashPaymentRequestId: cashRequest.Id,
                oldValues: new { cashRequest.Status },
                newValues: new { Status = CashPaymentRequestStatus.Confirmed, PaymentId = payment.Id },
                cancellationToken);

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                cashRequest.RequestedByUserId,
                title: "تم تأكيد دفعتك الكاش",
                message: $"تم تأكيد دفعتك الكاش بقيمة {cashRequest.Amount} في جمعية \"{cashRequest.Group.Name}\".",
                type: NotificationType.Payment,
                cancellationToken);

            if (cashRequest.GroupMember.UserId != cashRequest.RequestedByUserId)
            {
                // The requester was an active guarantor acting on the
                // member's behalf - the member themselves should also
                // know their installment was paid.
                await NotificationDispatcher.NotifyAsync(
                    _unitOfWork,
                    cashRequest.GroupMember.UserId,
                    title: "تم تسجيل دفعة على حسابك",
                    message: $"تم تسجيل دفعة كاش بقيمة {cashRequest.Amount} في جمعية \"{cashRequest.Group.Name}\" بواسطة ضامنك.",
                    type: NotificationType.Payment,
                    cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var cycleNumbers = installmentsById.Values.ToDictionary(i => i.Id, i => i.GroupCycle?.CycleNumber ?? 0);

            return cashRequest.ToResponse(cycleNumbers);
        }

        /// <summary>
        /// Same role set as PaymentAuthorizationGuard.EnsureCanRecordAsync
        /// (Owner/Manager/Collector) - confirming a cash claim is exactly
        /// as sensitive as recording a cash payment directly, since it has
        /// the same end effect on Installments.
        /// </summary>
        private Task EnsureCanConfirmAsync(Guid groupId, CancellationToken cancellationToken)
            => PaymentAuthorizationGuard.EnsureCanRecordAsync(_unitOfWork, _currentUser, groupId, cancellationToken);
    }
}
