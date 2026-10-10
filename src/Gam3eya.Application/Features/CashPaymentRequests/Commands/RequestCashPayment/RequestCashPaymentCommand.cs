using Gam3eya.Application.Common.Validation;
using System.Text.Json;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.CashPaymentRequests.Common;
using Gam3eya.Application.Features.CashPaymentRequests.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Payments.Common;
using Gam3eya.Application.Features.Payments.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.CashPaymentRequests.Commands.RequestCashPayment
{
    public record RequestCashPaymentCommand(
        Guid GroupId,
        Guid GroupMemberId,
        decimal Amount,
        string? Notes,
        IReadOnlyList<PaymentAllocationRequestItem> Allocations) : IRequest<CashPaymentRequestResponse>;

    public class RequestCashPaymentCommandValidator : AbstractValidator<RequestCashPaymentCommand>
    {
        public RequestCashPaymentCommandValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");

            RuleFor(x => x.GroupMemberId).NotEmpty().WithMessage("معرّف العضو مطلوب.");

            RuleFor(x => x.Amount)
                .GreaterThan(0).WithMessage("قيمة الدفعة يجب أن تكون أكبر من صفر.")
                .HasMoneyPrecision();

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
    /// Lets a member (or their active guarantor) self-report a cash
    /// payment WITHOUT it taking effect immediately - this only ever
    /// creates a <see cref="Domain.Entities.CashPaymentRequest"/> in
    /// <see cref="CashPaymentRequestStatus.PendingConfirmation"/>. No
    /// Payment is recorded and no Installment is touched here; that only
    /// happens once an Owner/Manager/Collector who is NOT the requester
    /// confirms the cash was actually received (see
    /// ConfirmCashPaymentRequestCommandHandler). This is the deliberate
    /// difference from CreatePaymentCommand, which records money
    /// immediately - cash has no independent confirmation the way a
    /// gateway webhook does, so a second human has to vouch for it before
    /// it can affect anyone's balance.
    /// </summary>
    public class RequestCashPaymentCommandHandler
        : IRequestHandler<RequestCashPaymentCommand, CashPaymentRequestResponse>
    {
        private const int MaxPendingRequestsPerMember = 5;

        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public RequestCashPaymentCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<CashPaymentRequestResponse> Handle(
            RequestCashPaymentCommand request,
            CancellationToken cancellationToken)
        {
            var requestedByUserId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.GroupId, cancellationToken)
                ?? throw new NotFoundException("Group", request.GroupId);

            var member = await PaymentLookupGuard.GetScopedMemberAsync(
                _unitOfWork, request.GroupId, request.GroupMemberId, cancellationToken);

            await EnsureCanRequestAsync(request.GroupId, member, requestedByUserId, cancellationToken);

            if (group.Status is Status.Completed or Status.Cancelled)
            {
                throw new ConflictException($"لا يمكن طلب تسجيل دفعات لجمعية في حالة '{group.Status}'.");
            }

            if (member.Status == GroupMemberStatus.Withdrawn)
            {
                throw new ConflictException("لا يمكن طلب دفعة لعضو منسحب من الجمعية.");
            }

            // Re-validated for real at confirmation time too (balances can
            // change between request and confirm) - this first pass just
            // fails fast with a clear error instead of letting an
            // obviously-wrong request sit in the queue.
            var installmentIds = request.Allocations.Select(a => a.InstallmentId).ToList();

            var installments = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query()
                .Include(i => i.GroupCycle)
                .Where(i => installmentIds.Contains(i.Id))
                .ToListAsync(cancellationToken);

            var installmentsById = installments.ToDictionary(i => i.Id);

            foreach (var allocation in request.Allocations)
            {
                if (!installmentsById.TryGetValue(allocation.InstallmentId, out var installment))
                {
                    throw new NotFoundException("Installment", allocation.InstallmentId);
                }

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

            // Bounded so a member can't flood the collector's queue with
            // endless pending claims - a legitimate member should never
            // need more than a handful open at once.
            var pendingCount = await _unitOfWork.Repository<Domain.Entities.CashPaymentRequest>().CountAsync(
                r => r.GroupMemberId == request.GroupMemberId
                     && r.Status == CashPaymentRequestStatus.PendingConfirmation,
                cancellationToken);

            if (pendingCount >= MaxPendingRequestsPerMember)
            {
                throw new ConflictException(
                    $"يوجد بالفعل {pendingCount} طلبات دفع كاش معلّقة لهذا العضو. " +
                    "يرجى انتظار تأكيد أو رفض الطلبات الحالية قبل تقديم طلب جديد.");
            }

            var cashPaymentRequest = new Domain.Entities.CashPaymentRequest
            {
                GroupId = request.GroupId,
                GroupMemberId = request.GroupMemberId,
                RequestedByUserId = requestedByUserId,
                Amount = request.Amount,
                Notes = request.Notes,
                AllocationsJson = JsonSerializer.Serialize(request.Allocations),
                Status = CashPaymentRequestStatus.PendingConfirmation,
            };

            await _unitOfWork.Repository<Domain.Entities.CashPaymentRequest>()
                .AddAsync(cashPaymentRequest, cancellationToken);

            await CashPaymentRequestAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "CashPaymentRequested",
                cashPaymentRequestId: cashPaymentRequest.Id,
                oldValues: null,
                newValues: new
                {
                    cashPaymentRequest.GroupId,
                    cashPaymentRequest.GroupMemberId,
                    cashPaymentRequest.Amount,
                    Allocations = request.Allocations,
                },
                cancellationToken);

            // Notify everyone who can confirm it - Owner/Manager/Collector
            // of this specific group - so the queue doesn't sit unnoticed.
            var confirmerUserIds = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Where(m => m.GroupId == request.GroupId
                            && m.Status == GroupMemberStatus.Active
                            && (m.Role == GroupMemberRole.Owner
                                || m.Role == GroupMemberRole.Manager
                                || m.Role == GroupMemberRole.Collector))
                .Select(m => m.UserId)
                .Where(uid => uid != requestedByUserId)
                .Distinct()
                .ToListAsync(cancellationToken);

            await NotificationDispatcher.NotifyManyAsync(
                _unitOfWork,
                confirmerUserIds,
                title: "طلب دفع كاش جديد",
                message: $"طلب دفع كاش بقيمة {request.Amount} في جمعية \"{group.Name}\" بانتظار تأكيدك.",
                type: NotificationType.Payment,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            cashPaymentRequest.Group = group;
            cashPaymentRequest.GroupMember = member;
            // GetScopedMemberAsync doesn't Include(m => m.User) - load it
            // separately so the immediate response after POST shows the
            // member's name instead of null (the next GET would show it
            // correctly regardless, since queries elsewhere do Include it,
            // but the response returned right here from this handler
            // wouldn't without this).
            member.User = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(member.UserId, cancellationToken) ?? member.User;
            cashPaymentRequest.RequestedByUser = member.UserId == requestedByUserId
                ? member.User
                : await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                    .GetByIdAsync(requestedByUserId, cancellationToken) ?? cashPaymentRequest.RequestedByUser;

            var cycleNumbers = installmentsById.Values
                .ToDictionary(i => i.Id, i => i.GroupCycle?.CycleNumber ?? 0);

            return cashPaymentRequest.ToResponse(cycleNumbers);
        }

        /// <summary>
        /// Only the member themselves, or an active Guarantor for them,
        /// may submit a cash claim - same set of actors
        /// PaymentAuthorizationGuard.EnsureCanRecordForMemberAsync allows
        /// for gateway self-service. Deliberately does NOT extend this to
        /// the group's Owner/Manager/Collector for someone else's
        /// installment: they already have the strictly more direct
        /// CreatePaymentCommand for that (no need to route through a
        /// second confirmation step for money they're recording
        /// themselves), and letting them "request" a claim they'd then
        /// need someone else to confirm would just be a confusing detour
        /// around the tool they already have.
        /// </summary>
        private async Task EnsureCanRequestAsync(
            Guid groupId,
            Domain.Entities.GroupMember targetMember,
            Guid userId,
            CancellationToken cancellationToken)
        {
            if (GroupAuthorizationGuard.IsGlobalAdmin(_currentUser))
            {
                return;
            }

            if (targetMember.UserId == userId)
            {
                return;
            }

            var isActiveGuarantor = await _unitOfWork.Repository<Domain.Entities.Guarantor>().AnyAsync(
                g => g.GroupMemberId == targetMember.Id
                     && g.GuarantorUserId == userId
                     && g.Status == GuarantorStatus.Active,
                cancellationToken);

            if (isActiveGuarantor)
            {
                return;
            }

            // Hide whether the group exists from a caller with no
            // relationship to it (IDOR protection) - same shape as the
            // rest of the app's authorization guards.
            var callerIsMember = await _unitOfWork.Repository<Domain.Entities.GroupMember>().AnyAsync(
                m => m.GroupId == groupId && m.UserId == userId && m.Status == GroupMemberStatus.Active,
                cancellationToken);

            if (callerIsMember)
            {
                throw new ForbiddenException(
                    "طلب دفع كاش متاح فقط للعضو نفسه أو لضامن نشط عنه.");
            }

            throw new NotFoundException("Group", groupId);
        }
    }
}
