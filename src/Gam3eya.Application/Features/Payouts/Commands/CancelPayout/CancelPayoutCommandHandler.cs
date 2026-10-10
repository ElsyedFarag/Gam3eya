using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Payouts.Common;
using Gam3eya.Application.Features.Payouts.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Payouts.Commands.CancelPayout
{
    public record CancelPayoutCommand(Guid PayoutId, string Reason) : IRequest<PayoutResponse>;

    public class CancelPayoutCommandValidator : AbstractValidator<CancelPayoutCommand>
    {
        public CancelPayoutCommandValidator()
        {
            RuleFor(x => x.PayoutId).NotEmpty().WithMessage("معرّف الصرف مطلوب.");

            RuleFor(x => x.Reason)
                .NotEmpty().WithMessage("سبب إلغاء الـ Payout مطلوب.")
                .MaximumLength(500).WithMessage("سبب الإلغاء طويل جدًا.");
        }
    }

    /// <summary>
    /// Cancels a Pending payout instead of deleting it - same "no Delete on
    /// financial transactions" rule as Payments. A Paid payout can never be
    /// cancelled here: its amount can't change after disbursement without a
    /// formal correction, which is a separate operation from this endpoint.
    /// Restricted to Owner/Manager.
    /// </summary>
    public class CancelPayoutCommandHandler : IRequestHandler<CancelPayoutCommand, PayoutResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public CancelPayoutCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PayoutResponse> Handle(CancelPayoutCommand request, CancellationToken cancellationToken)
        {
            var cancelledByUserId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var payout = await PayoutLookupGuard.GetByIdAsync(
                _unitOfWork, request.PayoutId, cancellationToken);

            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, payout.GroupId, cancellationToken);

            if (payout.Status == PayoutStatus.Paid)
            {
                throw new ConflictException(
                    "لا يمكن إلغاء Payout تم صرفه بالفعل - أي تصحيح لمبلغ مصروف يتم عبر عملية تصحيح رسمية منفصلة.");
            }

            if (payout.Status == PayoutStatus.Cancelled)
            {
                throw new ConflictException("هذا الـ Payout ملغى بالفعل.");
            }

            var oldValues = new { payout.Status };

            payout.Status = PayoutStatus.Cancelled;
            payout.CancelledAt = DateTime.UtcNow;
            payout.CancelledByUserId = cancelledByUserId;
            payout.CancellationReason = request.Reason;

            _unitOfWork.Repository<Domain.Entities.Payout>().Update(payout);

            // Cancelling the payout must never be a dead end: the cycle
            // this payout belongs to can only advance
            // (CycleProgressionService.AdvanceAfterPayoutAsync) once a
            // non-cancelled Payout for it is marked Paid. Without a
            // replacement, a cancelled Pending payout would permanently
            // strand its cycle - the beneficiary could never be paid and
            // the group could never complete. So cancellation immediately
            // creates a fresh Pending payout for the same cycle/beneficiary/
            // amount, ready to be corrected and paid normally. This mirrors
            // "reverse and re-record" for Payments (ReversePaymentCommand) -
            // the old record is kept, untouched, for audit history, and a
            // new one takes over going forward.
            var replacementPayout = new Domain.Entities.Payout
            {
                GroupId = payout.GroupId,
                GroupCycleId = payout.GroupCycleId,
                BeneficiaryMemberId = payout.BeneficiaryMemberId,
                Amount = payout.Amount,
                PayoutDate = payout.PayoutDate,
                Status = PayoutStatus.Pending,
            };

            await _unitOfWork.Repository<Domain.Entities.Payout>()
                .AddAsync(replacementPayout, cancellationToken);

            await PayoutAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "PayoutCancelled",
                payoutId: payout.Id,
                oldValues,
                newValues: new { payout.Status, payout.CancelledAt, Reason = request.Reason },
                cancellationToken);

            await PayoutAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "PayoutRecreatedAfterCancellation",
                payoutId: replacementPayout.Id,
                oldValues: null,
                newValues: new
                {
                    replacementPayout.GroupCycleId,
                    replacementPayout.BeneficiaryMemberId,
                    replacementPayout.Amount,
                    ReplacesPayoutId = payout.Id,
                },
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

            return payout.ToResponse();
        }
    }
}
