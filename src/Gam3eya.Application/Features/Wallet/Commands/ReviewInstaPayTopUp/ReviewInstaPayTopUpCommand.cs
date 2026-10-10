using Gam3eya.Application.Features.Admin.Common;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Application.Features.Wallet.Commands.ReviewInstaPayTopUp
{
    public record ReviewInstaPayTopUpCommand(Guid TopUpId, bool Approved, string? RejectionReason) : IRequest;

    public class ReviewInstaPayTopUpCommandValidator : AbstractValidator<ReviewInstaPayTopUpCommand>
    {
        public ReviewInstaPayTopUpCommandValidator()
        {
            RuleFor(x => x.TopUpId).NotEmpty();

            RuleFor(x => x.RejectionReason)
                .NotEmpty().WithMessage("سبب الرفض مطلوب.")
                .When(x => !x.Approved);

            RuleFor(x => x.RejectionReason).MaximumLength(500);
        }
    }

    /// <summary>
    /// Approved = the admin checked the InstaPay account and saw this transfer
    /// (this reference, this amount) arrive, so the wallet is credited the exact
    /// top-up amount. Everything - the ledger credit, Completed status,
    /// WalletTransactionId, notifications - is ONE SaveChangesAsync, guarded by the
    /// row's RowVersion, so two admins clicking at once can't credit twice.
    /// Rejected = nothing is credited; the reason is shown to the member.
    /// </summary>
    public class ReviewInstaPayTopUpCommandHandler : IRequestHandler<ReviewInstaPayTopUpCommand>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly ILogger<ReviewInstaPayTopUpCommandHandler> _logger;

        public ReviewInstaPayTopUpCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            ILogger<ReviewInstaPayTopUpCommandHandler> logger)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _logger = logger;
        }

        public async Task Handle(ReviewInstaPayTopUpCommand request, CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.WalletReview))
            {
                throw new UnauthorizedAccessException("Reviewing InstaPay top-ups is restricted to administrators.");
            }

            var reviewerId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var transaction = await _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>()
                .Query()
                .SingleOrDefaultAsync(
                    t => t.Id == request.TopUpId && t.Provider == PaymentGatewayProvider.InstaPay,
                    cancellationToken)
                ?? throw new NotFoundException("WalletTopUpTransaction", request.TopUpId);

            if (transaction.Status != PaymentGatewayTransactionStatus.UnderReview)
            {
                throw new ConflictException("تمت مراجعة هذا الطلب بالفعل، أو صاحبه لسه ما أرسلش الرقم المرجعي.");
            }

            string title;
            string message;

            if (request.Approved)
            {
                var reference = InstaPayReference.FromStorage(transaction.ProviderTransactionId);

                var ledgerEntry = await WalletLedger.ApplyAsync(
                    _unitOfWork,
                    transaction.UserId,
                    WalletTransactionType.TopUp,
                    transaction.Amount,
                    $"شحن المحفظة عبر إنستاباي (مرجع: {reference}).",
                    referenceId: transaction.Id,
                    cancellationToken);

                transaction.Status = PaymentGatewayTransactionStatus.Completed;
                transaction.WalletTransactionId = ledgerEntry.Id;
                transaction.FailureReason = null;

                title = "تم شحن المحفظة بنجاح";
                message = $"تم التأكد من تحويل إنستاباي وإضافة {transaction.Amount} إلى رصيد محفظتك.";
            }
            else
            {
                transaction.Status = PaymentGatewayTransactionStatus.Failed;
                transaction.FailureReason = request.RejectionReason;

                title = "تم رفض طلب شحن المحفظة";
                message = $"لم نتمكن من تأكيد تحويل إنستاباي بقيمة {transaction.Amount}. السبب: {request.RejectionReason}";
            }

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                transaction.UserId,
                title,
                message,
                NotificationType.Payment,
                cancellationToken);

            await PushNotificationDispatcher.EnqueueAsync(
                _unitOfWork,
                transaction.UserId,
                title,
                message,
                url: "/wallet",
                cancellationToken);

            await AdminAuditLogger.LogAsync(
                _unitOfWork, _currentUser,
                action: request.Approved ? "TopUpApproved" : "TopUpRejected",
                entityName: nameof(Domain.Entities.WalletTopUpTransaction),
                entityId: transaction.Id,
                oldValues: new { Status = PaymentGatewayTransactionStatus.UnderReview.ToString() },
                newValues: new
                {
                    Status = transaction.Status.ToString(),
                    transaction.Amount,
                    AffectedUserId = transaction.UserId,
                    transaction.FailureReason,
                },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "[InstaPayTopUp] {Decision} TopUpId={TopUpId} UserId={UserId} Amount={Amount} ReviewerId={ReviewerId}",
                request.Approved ? "Approved+credited" : "Rejected",
                transaction.Id, transaction.UserId, transaction.Amount, reviewerId);
        }
    }
}
