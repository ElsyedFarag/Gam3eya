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

namespace Gam3eya.Application.Features.Payouts.Commands.RequestPayout
{
    public record RequestPayoutCommand(Guid PayoutId) : IRequest<PayoutResponse>;

    public class RequestPayoutCommandValidator : AbstractValidator<RequestPayoutCommand>
    {
        public RequestPayoutCommandValidator()
        {
            RuleFor(x => x.PayoutId).NotEmpty().WithMessage("معرّف الصرف مطلوب.");
        }
    }

    /// <summary>
    /// Beneficiary self-service counterpart to PayPayoutCommandHandler:
    /// instead of a manager doing it on their behalf, the beneficiary
    /// claims their own payout directly. Both settle the exact same way
    /// now - straight into the beneficiary's in-system wallet, via the
    /// shared PayoutWalletCredit.SettleAsync (see its doc comment for
    /// why there's no external gateway call or payment-method choice
    /// here anymore). Cashing the balance out to a real PayPal/mobile
    /// wallet/Instapay account afterward is what
    /// RequestWalletWithdrawalCommand is for.
    ///
    /// Every eligibility check below mirrors PayPayoutCommandHandler
    /// exactly (group status, payout status, beneficiary status,
    /// outstanding installments, no double-payout for the cycle) - the
    /// two paths must never disagree about who's actually eligible to be
    /// paid, only about who's allowed to trigger it.
    /// </summary>
    public class RequestPayoutCommandHandler : IRequestHandler<RequestPayoutCommand, PayoutResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public RequestPayoutCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PayoutResponse> Handle(RequestPayoutCommand request, CancellationToken cancellationToken)
        {
            var beneficiaryUserId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var payout = await PayoutLookupGuard.GetByIdAsync(
                _unitOfWork, request.PayoutId, cancellationToken);

            var beneficiaryMember = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .GetByIdAsync(payout.BeneficiaryMemberId, cancellationToken)
                ?? throw new NotFoundException("GroupMember", payout.BeneficiaryMemberId);

            // Deliberately narrower than PayPayoutCommandHandler's
            // Owner/Manager check: this is "give ME my own money", so
            // only the beneficiary themselves (whose wallet it is) or a
            // global admin (support/troubleshooting) may trigger it - not
            // even that member's own guarantor, unlike the cash-payment-
            // request flow where a guarantor acting on someone else's
            // behalf makes sense.
            if (beneficiaryMember.UserId != beneficiaryUserId && !GroupAuthorizationGuard.IsGlobalAdmin(_currentUser))
            {
                // Hide whether the payout exists from anyone else, same
                // IDOR-avoidance shape used throughout this project.
                throw new NotFoundException("Payout", request.PayoutId);
            }

            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(payout.GroupId, cancellationToken)
                ?? throw new NotFoundException("Group", payout.GroupId);

            if (group.Status is Status.Cancelled or Status.Completed)
            {
                throw new ConflictException($"لا يمكن صرف مستحقات لجمعية في حالة '{group.Status}'.");
            }

            if (payout.Status == PayoutStatus.Paid)
            {
                throw new ConflictException("هذا المستحق مصروف بالفعل.");
            }

            if (payout.Status == PayoutStatus.Cancelled)
            {
                throw new ConflictException("هذا المستحق ملغى ولا يمكن صرفه.");
            }

            if (beneficiaryMember.Status != GroupMemberStatus.Active)
            {
                throw new ConflictException(
                    $"لا يمكن صرف مستحق لعضو في حالة '{beneficiaryMember.Status}'. تواصل مع مدير الجمعية.");
            }

            var outstandingInstallmentsTotal = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query()
                .Where(i => i.GroupCycleId == payout.GroupCycleId
                            && i.Status != InstallmentStatus.Cancelled)
                .SumAsync(i => (decimal?)(i.Amount - i.PaidAmount), cancellationToken) ?? 0m;

            if (outstandingInstallmentsTotal > 0m)
            {
                throw new ConflictException(
                    $"لا يمكن صرف مستحقك قبل تحصيل كل أقساط هذه الدورة - المبلغ المتبقي: {outstandingInstallmentsTotal}.");
            }

            var cycleAlreadyPaid = await _unitOfWork.Repository<Domain.Entities.Payout>().AnyAsync(
                p => p.GroupCycleId == payout.GroupCycleId
                     && p.Id != payout.Id
                     && p.Status == PayoutStatus.Paid,
                cancellationToken);

            if (cycleAlreadyPaid)
            {
                throw new ConflictException("تم صرف مستحق لنفس الدورة بالفعل.");
            }

            await PayoutWalletCredit.SettleAsync(
                _unitOfWork,
                payout,
                beneficiaryUserId: beneficiaryUserId,
                recordedByUserId: beneficiaryUserId,
                walletTransactionDescription: $"صرف مستحق - جمعية \"{group.Name}\"",
                notes: null,
                payoutDate: null,
                cancellationToken);

            await CycleProgressionService.AdvanceAfterPayoutAsync(
                _unitOfWork, payout.GroupId, payout.GroupCycleId, cancellationToken);

            await PayoutAuditLogger.LogAsync(
                _unitOfWork, _currentUser, "PayoutCreditedToWallet", payout.Id,
                oldValues: new { payout.Status },
                newValues: new { Status = PayoutStatus.Paid },
                cancellationToken);

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                beneficiaryUserId,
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
                .GetByIdAsync(beneficiaryUserId, cancellationToken) ?? payout.RecordedByUser;

            return payout.ToResponse();
        }
    }
}
