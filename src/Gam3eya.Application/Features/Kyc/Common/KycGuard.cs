using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Kyc.Common
{
    /// <summary>
    /// Gates membership (as Owner or Member, however the membership is
    /// created - CreateGroup, AcceptInvitation, or AddMember) in a
    /// "large" group behind an Approved KYC status - the actual policy
    /// enforcement this feature existed to eventually provide (see
    /// SubmitKycVerificationCommand's own doc comment, written before
    /// this guard existed, noting enforcement wasn't wired in yet).
    ///
    /// Same static-guard shape as SubscriptionLimitGuard, called at the
    /// same point in each handler (right after that guard's own check)
    /// so a group creation/join request fails all its "am I even allowed
    /// to do this" checks before anything is persisted.
    /// </summary>
    public static class KycGuard
    {
        /// <summary>
        /// Contribution-per-installment amount (in the group's own
        /// Currency) at or above which KYC becomes mandatory. A starting
        /// policy value, not a researched threshold - the project owner
        /// should tune this for their actual market/currency mix (it's
        /// compared against ContributionAmount regardless of Currency,
        /// so a multi-currency deployment may want this to vary by
        /// Currency instead of being one flat number).
        /// </summary>
        public const decimal LargeGroupContributionThreshold = 5000m;

        public static async Task EnsureVerifiedForLargeGroupAsync(
            IUnitOfWork unitOfWork,
            Guid userId,
            decimal contributionAmount,
            CancellationToken cancellationToken)
        {
            if (contributionAmount < LargeGroupContributionThreshold)
            {
                return;
            }

            var kycStatus = await unitOfWork.Repository<ApplicationUser>()
                .Query()
                .Where(u => u.Id == userId)
                .Select(u => u.KycStatus)
                .FirstOrDefaultAsync(cancellationToken);

            if (kycStatus != KycStatus.Approved)
            {
                throw new ConflictException(
                    $"الجمعيات بقيمة مساهمة {LargeGroupContributionThreshold:0} أو أكثر تتطلب توثيق الهوية (KYC) أولاً - " +
                    "وثّق هويتك من صفحة البروفايل ثم أعد المحاولة بعد قبول الطلب.");
            }
        }
    }
}
