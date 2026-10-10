using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Users.Commands.RequestAccountDeletion
{
    /// <summary>
    /// GDPR-style "right to erasure", adapted to this domain's hard
    /// constraint that financial records (Payments, Installments,
    /// Payouts, AuditLogs) are never deleted - see the domain's "no
    /// deletion of financial records" rule. Instead of a hard delete,
    /// an eligible account is anonymized: PII fields on
    /// <see cref="ApplicationUser"/> are overwritten, the account is
    /// deactivated, and every session is revoked - but the row itself,
    /// and every Payment/Installment/Payout it's referenced by, stays
    /// exactly where it was, satisfying both "the user's personal data
    /// is gone" and "the group's financial history is intact".
    ///
    /// Only allowed when the user has no unresolved financial
    /// obligation anywhere in the app - see Handle's five checks. This
    /// is deliberately conservative (a user mid-cycle in one group
    /// can't delete their account just because their obligations in
    /// every OTHER group are settled) rather than attempting a
    /// per-group partial anonymization, which would leave the account
    /// in a confusing half-deleted state.
    /// </summary>
    public record RequestAccountDeletionCommand : IRequest;

    public class RequestAccountDeletionCommandHandler : IRequestHandler<RequestAccountDeletionCommand>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IAvatarStorageService _avatarStorage;
        private readonly IRefreshTokenService _refreshTokenService;

        public RequestAccountDeletionCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            UserManager<ApplicationUser> userManager,
            IAvatarStorageService avatarStorage,
            IRefreshTokenService refreshTokenService)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _userManager = userManager;
            _avatarStorage = avatarStorage;
            _refreshTokenService = refreshTokenService;
        }

        public async Task Handle(RequestAccountDeletionCommand request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var blockingReasons = await GetBlockingReasonsAsync(userId, cancellationToken);

            if (blockingReasons.Count > 0)
            {
                throw new Common.Exceptions.ValidationException(
                    new Dictionary<string, string[]> { ["account"] = blockingReasons.ToArray() });
            }

            var user = await _userManager.FindByIdAsync(userId.ToString())
                ?? throw new NotFoundException("User", userId);

            if (user.ProfilePictureUrl is not null)
            {
                _avatarStorage.Delete(user.ProfilePictureUrl);
            }

            // A fresh, unguessable value both as the new (still
            // Identity-unique) email and as a stable "which anonymized
            // row is this" marker for support - never derived from
            // anything the user could recognize as their own data.
            var anonymousId = Guid.NewGuid();

            user.FirstName = "مستخدم";
            user.LastName = "محذوف";
            user.Email = $"deleted-{anonymousId}@deleted.gam3eya.local";
            user.NormalizedEmail = user.Email.ToUpperInvariant();
            user.UserName = user.Email;
            user.NormalizedUserName = user.Email.ToUpperInvariant();
            user.EmailConfirmed = false;
            user.PhoneNumber = null;
            user.PhoneNumberConfirmed = false;
            user.TwoFactorEnabled = false;
            user.ProfilePictureUrl = null;
            user.IsActive = false; // this is what actually blocks sign-in - see LoginCommandHandler
            user.DeletedAt = DateTime.UtcNow;

            var updateResult = await _userManager.UpdateAsync(user);

            if (!updateResult.Succeeded)
            {
                var errors = updateResult.Errors
                    .GroupBy(x => x.Code)
                    .ToDictionary(x => x.Key, x => x.Select(e => e.Description).ToArray());

                throw new Common.Exceptions.ValidationException(errors);
            }

            // Regenerating the security stamp invalidates every existing
            // JWT issued to this account (see the JWT validation logic
            // that checks it), on top of revoking refresh tokens below -
            // together these guarantee no already-issued token can keep
            // this session alive after anonymization.
            await _userManager.UpdateSecurityStampAsync(user);
            await _refreshTokenService.RevokeAllActiveForUserAsync(
                userId,
                _currentUser.IpAddress,
                "Account deletion/anonymization",
                cancellationToken);

            var pushSubscriptions = await _unitOfWork.Repository<PushSubscription>()
                .Query()
                .Where(s => s.UserId == userId)
                .ToListAsync(cancellationToken);

            foreach (var subscription in pushSubscriptions)
            {
                _unitOfWork.Repository<PushSubscription>().Remove(subscription);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        private async Task<List<string>> GetBlockingReasonsAsync(Guid userId, CancellationToken cancellationToken)
        {
            var reasons = new List<string>();
            var nonTerminalStatuses = new[] { Status.Draft, Status.Pending, Status.Active, Status.Paused };

            var ownsActiveGroup = await _unitOfWork.Repository<GroupMember>()
                .Query()
                .AnyAsync(
                    m => m.UserId == userId
                        && m.Role == GroupMemberRole.Owner
                        && nonTerminalStatuses.Contains(m.Group.Status),
                    cancellationToken);

            if (ownsActiveGroup)
            {
                reasons.Add("أنت مالك جمعية لسه نشطة - لازم تنقل الملكية أو تُكمل/تُلغي الجمعية أولاً.");
            }

            var unresolvedInstallmentStatuses = new[]
            {
                InstallmentStatus.Pending, InstallmentStatus.PartiallyPaid, InstallmentStatus.Overdue,
            };

            var hasUnpaidInstallments = await _unitOfWork.Repository<Installment>()
                .Query()
                .AnyAsync(
                    i => i.GroupMember.UserId == userId
                        && i.GroupMember.Status == GroupMemberStatus.Active
                        && unresolvedInstallmentStatuses.Contains(i.Status),
                    cancellationToken);

            if (hasUnpaidInstallments)
            {
                reasons.Add("لسه عندك أقساط غير مسددة في جمعية واحدة أو أكتر.");
            }

            var hasPendingPayout = await _unitOfWork.Repository<Payout>()
                .Query()
                .AnyAsync(
                    p => p.BeneficiaryMember.UserId == userId && p.Status == PayoutStatus.Pending,
                    cancellationToken);

            if (hasPendingPayout)
            {
                reasons.Add("في مبلغ سحب مستحق لك لسه ماتصرفش.");
            }

            var isActiveGuarantor = await _unitOfWork.Repository<Guarantor>()
                .Query()
                .AnyAsync(
                    g => g.GuarantorUserId == userId && g.Status == GuarantorStatus.Active,
                    cancellationToken);

            if (isActiveGuarantor)
            {
                reasons.Add("أنت ضامن نشط لعضو تاني - لازم تُلغي الضمان أولاً.");
            }

            var hasPendingCashRequest = await _unitOfWork.Repository<CashPaymentRequest>()
                .Query()
                .AnyAsync(
                    r => r.RequestedByUserId == userId && r.Status == CashPaymentRequestStatus.PendingConfirmation,
                    cancellationToken);

            if (hasPendingCashRequest)
            {
                reasons.Add("عندك طلب دفعة نقدية لسه مستني تأكيد.");
            }

            return reasons;
        }
    }
}
