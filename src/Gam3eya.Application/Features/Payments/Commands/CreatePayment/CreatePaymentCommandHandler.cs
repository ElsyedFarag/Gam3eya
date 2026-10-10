using Gam3eya.Application.Common.Validation;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Payments.Common;
using Gam3eya.Application.Features.Payments.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Payments.Commands.CreatePayment
{
    public record CreatePaymentCommand(
        Guid GroupId,
        Guid GroupMemberId,
        decimal Amount,
        DateTime? PaymentDate,
        PaymentMethod PaymentMethod,
        string? ReferenceNumber,
        string? Notes,
        IReadOnlyList<PaymentAllocationRequestItem> Allocations) : IRequest<PaymentResponse>;

    public class CreatePaymentCommandValidator : AbstractValidator<CreatePaymentCommand>
    {
        public CreatePaymentCommandValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");

            RuleFor(x => x.GroupMemberId).NotEmpty().WithMessage("معرّف العضو مطلوب.");

            RuleFor(x => x.Amount)
                .GreaterThan(0).WithMessage("قيمة الدفعة يجب أن تكون أكبر من صفر.")
                .HasMoneyPrecision();

            RuleFor(x => x.PaymentMethod)
                .IsInEnum().WithMessage("طريقة الدفع غير صحيحة.");

            RuleFor(x => x.ReferenceNumber)
                .MaximumLength(50).WithMessage("الرقم المرجعي طويل جدًا.");

            RuleFor(x => x.Notes)
                .MaximumLength(500).WithMessage("الملاحظات طويلة جدًا.");

            RuleFor(x => x.Allocations)
                .NotEmpty().WithMessage("يجب تحديد توزيع الدفعة على قسط واحد على الأقل.");

            RuleForEach(x => x.Allocations).ChildRules(allocation =>
            {
                allocation.RuleFor(a => a.InstallmentId)
                    .NotEmpty().WithMessage("معرّف القسط مطلوب.");

                allocation.RuleFor(a => a.Amount)
                    .GreaterThan(0).WithMessage("قيمة التوزيع يجب أن تكون أكبر من صفر.")
                .HasMoneyPrecision();
            });

            RuleFor(x => x)
                .Must(x => x.Allocations.Select(a => a.InstallmentId).Distinct().Count() == x.Allocations.Count)
                .WithMessage("لا يمكن تكرار نفس القسط أكثر من مرة في توزيع الدفعة.")
                .When(x => x.Allocations.Count > 0);

            RuleFor(x => x)
                .Must(x => x.Allocations.Sum(a => a.Amount) == x.Amount)
                .WithMessage("إجمالي توزيع الدفعة يجب أن يساوي قيمة الدفعة بالكامل.")
                .When(x => x.Allocations.Count > 0);
        }
    }

    /// <summary>
    /// Records a Payment and splits it across one or more Installments in a
    /// single atomic operation (Payment + PaymentAllocations + Installment
    /// status updates + AuditLog all go through one SaveChangesAsync call,
    /// which EF Core wraps in one database transaction - matching the
    /// "Begin Transaction / Validate -> Create Payment -> Create
    /// PaymentAllocation -> Update Installment status -> Create AuditLog /
    /// Commit or Rollback" flow from the requirements).
    ///
    /// Every allocation is re-validated against the installment's actual
    /// remaining balance server-side - the client only proposes the split
    /// (e.g. Payment=2000 -> Installment#5=1000 + Installment#6=1000), it
    /// never dictates outstanding amounts.
    /// </summary>
    public class CreatePaymentCommandHandler : IRequestHandler<CreatePaymentCommand, PaymentResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public CreatePaymentCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaymentResponse> Handle(CreatePaymentCommand request, CancellationToken cancellationToken)
        {
            var recordedByUserId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.GroupId, cancellationToken)
                ?? throw new NotFoundException("Group", request.GroupId);

            // No Payment for a member who isn't actually in the group.
            var member = await PaymentLookupGuard.GetScopedMemberAsync(
                _unitOfWork, request.GroupId, request.GroupMemberId, cancellationToken);

            await PaymentAuthorizationGuard.EnsureCanRecordForMemberAsync(
                _unitOfWork, _currentUser, request.GroupId, request.GroupMemberId, cancellationToken);

            if (group.Status is Status.Completed or Status.Cancelled)
            {
                throw new ConflictException($"لا يمكن تسجيل دفعات لجمعية في حالة '{group.Status}'.");
            }

            if (member.Status == GroupMemberStatus.Withdrawn)
            {
                throw new ConflictException("لا يمكن تسجيل دفعة لعضو منسحب من الجمعية.");
            }

            // Load every targeted installment in one shot so we can
            // validate group/member ownership and remaining balance for
            // each allocation server-side.
            var installmentIds = request.Allocations.Select(a => a.InstallmentId).ToList();

            var installments = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query()
                .Where(i => installmentIds.Contains(i.Id))
                .ToListAsync(cancellationToken);

            var installmentsById = installments.ToDictionary(i => i.Id);

            foreach (var allocation in request.Allocations)
            {
                if (!installmentsById.TryGetValue(allocation.InstallmentId, out var installment))
                {
                    throw new NotFoundException("Installment", allocation.InstallmentId);
                }

                // Cross-group / cross-member allocation is explicitly
                // forbidden by the business rules - checked before the
                // amount so a caller never learns another group's
                // installment even exists.
                if (installment.GroupId != request.GroupId || installment.GroupMemberId != request.GroupMemberId)
                {
                    throw new NotFoundException("Installment", allocation.InstallmentId);
                }

                if (installment.Status == InstallmentStatus.Cancelled)
                {
                    throw new ConflictException($"القسط {installment.Id} ملغى ولا يمكن تحصيل دفعات عليه.");
                }

                if (allocation.Amount > installment.RemainingAmount)
                {
                    throw new ConflictException(
                        $"قيمة التوزيع ({allocation.Amount}) تتجاوز المتبقي على القسط {installment.Id} ({installment.RemainingAmount}).");
                }
            }

            var payment = new Domain.Entities.Payment
            {
                GroupId = request.GroupId,
                GroupMemberId = request.GroupMemberId,
                Amount = request.Amount,
                PaymentDate = request.PaymentDate ?? DateTime.UtcNow,
                PaymentMethod = request.PaymentMethod,
                ReferenceNumber = request.ReferenceNumber,
                Notes = request.Notes,
                RecordedByUserId = recordedByUserId,
            };

            await _unitOfWork.Repository<Domain.Entities.Payment>().AddAsync(payment, cancellationToken);

            var utcNow = DateTime.UtcNow;

            foreach (var allocationRequest in request.Allocations)
            {
                var installment = installmentsById[allocationRequest.InstallmentId];

                var paymentAllocation = new Domain.Entities.PaymentAllocation
                {
                    Payment = payment,
                    InstallmentId = installment.Id,
                    AllocatedAmount = allocationRequest.Amount,
                };

                await _unitOfWork.Repository<Domain.Entities.PaymentAllocation>()
                    .AddAsync(paymentAllocation, cancellationToken);

                installment.PaidAmount += allocationRequest.Amount;
                InstallmentStatusCalculator.Recalculate(installment, utcNow);
                _unitOfWork.Repository<Domain.Entities.Installment>().Update(installment);
            }

            await PaymentAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "PaymentRecorded",
                paymentId: payment.Id,
                oldValues: null,
                newValues: new
                {
                    payment.GroupId,
                    payment.GroupMemberId,
                    payment.Amount,
                    payment.PaymentMethod,
                    Allocations = request.Allocations,
                },
                cancellationToken);

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                member.UserId,
                title: "تم تسجيل دفعة",
                message: $"تم تسجيل دفعة بقيمة {request.Amount} في جمعية \"{group.Name}\".",
                type: NotificationType.Payment,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // Assign only when the lookup actually found a row: this is a
            // non-nullable EF navigation property, and the old `?? member.User`
            // fallback could only ever be null anyway (`??=` runs precisely
            // when it is null) - which is what CS8601 was pointing at.
            if (member.User is null)
            {
                var loadedUser = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                    .GetByIdAsync(member.UserId, cancellationToken);

                if (loadedUser is not null)
                {
                    member.User = loadedUser;
                }
            }
            payment.GroupMember = member;
            payment.RecordedByUser = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(recordedByUserId, cancellationToken) ?? payment.RecordedByUser;

            foreach (var allocation in payment.PaymentAllocations)
            {
                allocation.Installment = installmentsById[allocation.InstallmentId];
            }

            return payment.ToResponse();
        }
    }
}
