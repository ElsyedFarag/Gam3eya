using Gam3eya.Application.Features.FeatureFlags.Common;
using Gam3eya.Application.Features.Admin.Common;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Wallet.Commands.ReviewWalletWithdrawal
{
    public record ReviewWalletWithdrawalCommand(
        Guid WithdrawalId,
        bool Approved,
        string? RejectionReason
    ) : IRequest;

    public class ReviewWalletWithdrawalCommandValidator : AbstractValidator<ReviewWalletWithdrawalCommand>
    {
        public ReviewWalletWithdrawalCommandValidator()
        {
            RuleFor(x => x.WithdrawalId).NotEmpty();

            RuleFor(x => x.RejectionReason)
                .NotEmpty()
                .WithMessage("سبب الرفض مطلوب.")
                .When(x => !x.Approved);

            RuleFor(x => x.RejectionReason).MaximumLength(500);
        }
    }

    /// <summary>
    /// Approved = the admin has already sent the money externally (bank
    /// transfer/Vodafone Cash) and is just recording that here - nothing
    /// further happens to the wallet, since RequestWalletWithdrawalCommand
    /// already debited it. Rejected = the reverse: the money never left
    /// the platform, so it's refunded back to the wallet via a Refund
    /// ledger entry.
    /// </summary>
    public class ReviewWalletWithdrawalCommandHandler : IRequestHandler<ReviewWalletWithdrawalCommand>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IFeatureFlagService _featureFlags;

        public ReviewWalletWithdrawalCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IFeatureFlagService featureFlags)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _featureFlags = featureFlags;
        }

        public async Task Handle(ReviewWalletWithdrawalCommand request, CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.WalletReview))
            {
                throw new UnauthorizedAccessException("Reviewing wallet withdrawals is restricted to administrators.");
            }

            // Approving sends real money out; rejecting only gives it back,
            // so it stays available while withdrawals are paused.
            if (request.Approved)
            {
                await _featureFlags.EnsureNotPausedAsync(
                    EmergencyControls.PauseWithdrawals,
                    "الموافقة على السحب متوقفة مؤقتًا (إيقاف طارئ). يمكنك رفض الطلب لاسترداد المبلغ، أو انتظر رفع الإيقاف.",
                    cancellationToken);
            }

            var withdrawal = await _unitOfWork.Repository<Domain.Entities.WalletWithdrawalRequest>()
                .GetByIdAsync(request.WithdrawalId, cancellationToken)
                ?? throw new NotFoundException("WalletWithdrawalRequest", request.WithdrawalId);

            if (withdrawal.Status != WalletWithdrawalStatus.Pending)
            {
                throw new ConflictException("تمت مراجعة هذا الطلب بالفعل.");
            }

            var reviewerId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var previousStatus = withdrawal.Status;

            withdrawal.Status = request.Approved ? WalletWithdrawalStatus.Completed : WalletWithdrawalStatus.Rejected;
            withdrawal.ReviewedByUserId = reviewerId;
            withdrawal.ReviewedAt = DateTime.UtcNow;
            withdrawal.RejectionReason = request.Approved ? null : request.RejectionReason;

            _unitOfWork.Repository<Domain.Entities.WalletWithdrawalRequest>().Update(withdrawal);

            string title;
            string message;

            if (request.Approved)
            {
                title = "تم تنفيذ طلب السحب";
                message = $"تم تحويل مبلغ {withdrawal.Amount} إلى {withdrawal.Destination}.";
            }
            else
            {
                await Common.WalletLedger.ApplyAsync(
                    _unitOfWork,
                    withdrawal.UserId,
                    WalletTransactionType.Refund,
                    withdrawal.Amount,
                    $"استرداد طلب سحب مرفوض: {request.RejectionReason}",
                    referenceId: withdrawal.Id,
                    cancellationToken);

                title = "تم رفض طلب السحب";
                message = $"تم رفض طلب سحب {withdrawal.Amount} وإرجاعه لرصيد محفظتك. السبب: {request.RejectionReason}";
            }

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                withdrawal.UserId,
                title,
                message,
                NotificationType.Payment,
                cancellationToken);

            await PushNotificationDispatcher.EnqueueAsync(
                _unitOfWork,
                withdrawal.UserId,
                title,
                message,
                url: "/wallet",
                cancellationToken);

            await AdminAuditLogger.LogAsync(
                _unitOfWork, _currentUser,
                action: request.Approved ? "WithdrawalApproved" : "WithdrawalRejected",
                entityName: nameof(Domain.Entities.WalletWithdrawalRequest),
                entityId: withdrawal.Id,
                oldValues: new { Status = previousStatus.ToString() },
                newValues: new
                {
                    Status = withdrawal.Status.ToString(),
                    withdrawal.Amount,
                    AffectedUserId = withdrawal.UserId,
                    withdrawal.RejectionReason,
                },
                cancellationToken);

            try
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Someone else (another admin, or a retried request without
                // a matching Idempotency-Key) reviewed this exact
                // withdrawal between our read and our save - RowVersion
                // caught it. Report the same friendly conflict a second
                // *sequential* review would get from the Pending check
                // above, rather than a raw concurrency error - and, most
                // importantly, do NOT retry this Handle from the top: on
                // the Rejected branch that would replay the wallet refund
                // a second time.
                throw new ConflictException("تمت مراجعة هذا الطلب بالفعل.");
            }
        }
    }
}
