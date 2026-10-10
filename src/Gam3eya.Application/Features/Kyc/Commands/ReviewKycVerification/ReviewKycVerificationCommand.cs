using Gam3eya.Application.Features.Admin.Common;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Kyc.Commands.ReviewKycVerification
{
    public record ReviewKycVerificationCommand(
        Guid VerificationId,
        bool Approved,
        string? RejectionReason
    ) : IRequest;

    public class ReviewKycVerificationCommandValidator : AbstractValidator<ReviewKycVerificationCommand>
    {
        public ReviewKycVerificationCommandValidator()
        {
            RuleFor(x => x.VerificationId).NotEmpty();

            RuleFor(x => x.RejectionReason)
                .NotEmpty()
                .WithMessage("سبب الرفض مطلوب.")
                .When(x => !x.Approved);

            RuleFor(x => x.RejectionReason).MaximumLength(500);
        }
    }

    public class ReviewKycVerificationCommandHandler : IRequestHandler<ReviewKycVerificationCommand>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public ReviewKycVerificationCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task Handle(ReviewKycVerificationCommand request, CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.KycReview))
            {
                throw new UnauthorizedAccessException("Reviewing KYC submissions is restricted to administrators.");
            }

            var verification = await _unitOfWork.Repository<KycVerification>()
                .GetByIdAsync(request.VerificationId, cancellationToken)
                ?? throw new NotFoundException("KycVerification", request.VerificationId);

            if (verification.Status != KycStatus.Pending)
            {
                // Whoever else already reviewed this beat the current
                // admin to it (two admins opening the same queue entry) -
                // surfaced as a conflict rather than silently
                // overwriting a decision that's already been acted on
                // (the user may have already been notified of the first
                // outcome).
                throw new ConflictException("تمت مراجعة هذا الطلب بالفعل.");
            }

            var reviewerId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var previousStatus = verification.Status;

            verification.Status = request.Approved ? KycStatus.Approved : KycStatus.Rejected;
            verification.ReviewedByUserId = reviewerId;
            verification.ReviewedAt = DateTime.UtcNow;
            verification.RejectionReason = request.Approved ? null : request.RejectionReason;

            _unitOfWork.Repository<KycVerification>().Update(verification);

            var user = await _unitOfWork.Repository<ApplicationUser>()
                .GetByIdAsync(verification.UserId, cancellationToken)
                ?? throw new NotFoundException("User", verification.UserId);

            user.KycStatus = verification.Status;
            _unitOfWork.Repository<ApplicationUser>().Update(user);

            var title = request.Approved ? "تم توثيق هويتك" : "لم يتم قبول توثيق الهوية";
            var message = request.Approved
                ? "تهانينا! تم توثيق هويتك بنجاح."
                : $"لم يتم قبول طلب توثيق الهوية. السبب: {request.RejectionReason}";

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                user.Id,
                title,
                message,
                NotificationType.System,
                cancellationToken);

            await PushNotificationDispatcher.EnqueueAsync(
                _unitOfWork,
                user.Id,
                title,
                message,
                url: "/settings/profile",
                cancellationToken);

            await AdminAuditLogger.LogAsync(
                _unitOfWork, _currentUser,
                action: request.Approved ? "KycApproved" : "KycRejected",
                entityName: nameof(KycVerification),
                entityId: verification.Id,
                oldValues: new { Status = previousStatus.ToString() },
                newValues: new
                {
                    Status = verification.Status.ToString(),
                    AffectedUserId = verification.UserId,
                    verification.RejectionReason,
                },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
