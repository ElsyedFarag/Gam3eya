using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Cycles.Common;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Payouts.Common;
using Gam3eya.Application.Features.Payouts.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Payouts.Commands.PayPayout
{
    public record PayPayoutCommand(
        Guid PayoutId,
        string? Notes,
        DateTime? PayoutDate) : IRequest<PayoutResponse>;

    public class PayPayoutCommandValidator : AbstractValidator<PayPayoutCommand>
    {
        public PayPayoutCommandValidator()
        {
            RuleFor(x => x.PayoutId).NotEmpty().WithMessage("معرّف الصرف مطلوب.");

            RuleFor(x => x.Notes)
                .MaximumLength(500).WithMessage("الملاحظات طويلة جدًا.");
        }
    }

    /// <summary>
    /// Marks a Pending payout as Paid and credits the amount straight
    /// into the beneficiary's wallet (see PayoutWalletCredit) - restricted
    /// to Owner/Manager (disbursement is more sensitive than collection).
    /// This is the "do it on the beneficiary's behalf" counterpart to
    /// RequestPayoutCommandHandler's self-service "claim it myself"; both
    /// settle the exact same way. Guards against paying the same cycle
    /// twice from two directions: this specific payout must still be
    /// Pending, AND no other Paid payout may already exist for the same
    /// GroupCycleId - defensive in case more than one payout row ever
    /// ends up attached to a cycle.
    ///
    /// Paying the payout is also the real-world signal that the cycle is
    /// done, so this closes the loop with <see cref="CycleProgressionService"/>:
    /// the paid cycle is marked Completed, the next Pending cycle (if any)
    /// becomes Active, and the Group itself is marked Completed once its
    /// last cycle is settled.
    /// </summary>
    public class PayPayoutCommandHandler : IRequestHandler<PayPayoutCommand, PayoutResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public PayPayoutCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PayoutResponse> Handle(PayPayoutCommand request, CancellationToken cancellationToken)
        {
            var recordedByUserId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var payout = await PayoutLookupGuard.GetByIdAsync(
                _unitOfWork, request.PayoutId, cancellationToken);

            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, payout.GroupId, cancellationToken);

            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(payout.GroupId, cancellationToken)
                ?? throw new NotFoundException("Group", payout.GroupId);

            if (group.Status == Status.Cancelled)
            {
                throw new ConflictException("لا يمكن صرف Payout لجمعية ملغاة.");
            }

            // A manually Completed group (CompleteGroupCommand) now refuses
            // to complete while any cycle is unsettled, so in the normal
            // path this can't happen - but a group that reached Completed
            // through the automatic path (CycleProgressionService, once
            // every cycle's payout is Paid) should never see a *new*
            // payout paid afterwards either. Keeps "Completed" meaning the
            // same thing PayPayout already enforces for "Cancelled": no
            // more money moves once the group is closed.
            if (group.Status == Status.Completed)
            {
                throw new ConflictException("لا يمكن صرف Payout لجمعية منتهية بالفعل.");
            }

            if (payout.Status == PayoutStatus.Paid)
            {
                throw new ConflictException("هذا الـ Payout مصروف بالفعل ولا يمكن صرفه مرة أخرى.");
            }

            if (payout.Status == PayoutStatus.Cancelled)
            {
                throw new ConflictException("هذا الـ Payout ملغى ولا يمكن صرفه.");
            }

            var beneficiaryMember = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .GetByIdAsync(payout.BeneficiaryMemberId, cancellationToken)
                ?? throw new NotFoundException("GroupMember", payout.BeneficiaryMemberId);

            // A member who withdrew or was suspended after this cycle was
            // generated can't simply be paid as if nothing happened - see
            // WithdrawMemberCommandHandler/SuspendMemberCommandHandler,
            // neither of which resolves an already-pending payout on their
            // own. Disbursement has to be a deliberate decision by a
            // manager (reassign, cancel, or reactivate the member first),
            // not something that happens to succeed silently.
            if (beneficiaryMember.Status != GroupMemberStatus.Active)
            {
                throw new ConflictException(
                    $"لا يمكن صرف Payout لعضو في حالة '{beneficiaryMember.Status}'. " +
                    "يجب إعادة تفعيل العضو أولًا، أو إلغاء هذا الـ Payout وتسويته يدويًا.");
            }

            // The core rule this system exists to enforce: nobody's share
            // goes out until everyone has actually paid into the cycle.
            // Cancelled installments (e.g. from a withdrawn member - see
            // WithdrawMemberCommandHandler) don't count against this, since
            // there's no longer any expectation they'll be collected.
            var outstandingInstallmentsTotal = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query()
                .Where(i => i.GroupCycleId == payout.GroupCycleId
                            && i.Status != Domain.Enums.InstallmentStatus.Cancelled)
                .SumAsync(i => (decimal?)(i.Amount - i.PaidAmount), cancellationToken) ?? 0m;

            if (outstandingInstallmentsTotal > 0m)
            {
                throw new ConflictException(
                    $"لا يمكن صرف Payout قبل تحصيل كل أقساط هذه الدورة - المبلغ المتبقي: {outstandingInstallmentsTotal}.");
            }

            // No double payout for the same cycle, even across two
            // different Payout rows.
            var cycleAlreadyPaid = await _unitOfWork.Repository<Domain.Entities.Payout>().AnyAsync(
                p => p.GroupCycleId == payout.GroupCycleId
                     && p.Id != payout.Id
                     && p.Status == PayoutStatus.Paid,
                cancellationToken);

            if (cycleAlreadyPaid)
            {
                throw new ConflictException("تم صرف Payout لنفس الدورة بالفعل.");
            }

            var oldValues = new { payout.Status };

            await PayoutWalletCredit.SettleAsync(
                _unitOfWork,
                payout,
                beneficiaryUserId: beneficiaryMember.UserId,
                recordedByUserId: recordedByUserId,
                walletTransactionDescription: $"صرف مستحق - جمعية \"{group.Name}\"",
                notes: request.Notes,
                payoutDate: request.PayoutDate,
                cancellationToken);

            await CycleProgressionService.AdvanceAfterPayoutAsync(
                _unitOfWork, payout.GroupId, payout.GroupCycleId, cancellationToken);

            await PayoutAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "PayoutPaid",
                payoutId: payout.Id,
                oldValues,
                newValues: new { payout.Status, payout.PayoutDate, payout.PaymentMethod },
                cancellationToken);

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                beneficiaryMember.UserId,
                title: "تم صرف مستحقاتك",
                message: $"تم إضافة مبلغ {payout.Amount} إلى رصيد محفظتك من جمعية \"{group.Name}\".",
                type: NotificationType.Payment,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // Assign only when the lookup actually found a row: this is a
            // non-nullable EF navigation property, and the old `?? payout.GroupCycle`
            // fallback could only ever be null anyway (`??=` runs precisely
            // when it is null) - which is what CS8601 was pointing at.
            if (payout.GroupCycle is null)
            {
                var loadedGroupCycle = await _unitOfWork.Repository<Domain.Entities.GroupCycle>()
                    .GetByIdAsync(payout.GroupCycleId, cancellationToken);

                if (loadedGroupCycle is not null)
                {
                    payout.GroupCycle = loadedGroupCycle;
                }
            }

            payout.BeneficiaryMember ??= await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Include(m => m.User)
                .AsNoTracking()
                .SingleAsync(m => m.Id == payout.BeneficiaryMemberId, cancellationToken);

            payout.RecordedByUser = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(recordedByUserId, cancellationToken) ?? payout.RecordedByUser;

            return payout.ToResponse();
        }
    }
}
