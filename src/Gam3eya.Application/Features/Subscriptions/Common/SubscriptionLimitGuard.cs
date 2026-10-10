using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Subscriptions.Common
{
    /// <summary>
    /// Central place for "does this user's current plan allow one more X"
    /// checks, plus the lazy get-or-create of a user's Subscription row -
    /// every user is their own tenant, so a brand-new account simply has
    /// no Subscription row yet until it's first needed (at signup we'd
    /// rather not touch the DB an extra time for something most users
    /// never look at).
    /// </summary>
    public static class SubscriptionLimitGuard
    {
        /// <summary>Groups in these statuses no longer count against
        /// MaxActiveGroups - they're done, one way or another.</summary>
        private static readonly Status[] TerminalGroupStatuses = [Status.Completed, Status.Cancelled];

        /// <summary>The plan every lapsed/never-subscribed user falls back to. Throws if none is configured - a deployment without a default plan is a setup error, not a recoverable runtime state.</summary>
        public static async Task<Domain.Entities.Plan> GetDefaultPlanAsync(
            IUnitOfWork unitOfWork,
            CancellationToken cancellationToken)
        {
            return await unitOfWork.Repository<Domain.Entities.Plan>()
                .Query()
                .SingleOrDefaultAsync(p => p.IsDefault, cancellationToken)
                ?? throw new InvalidOperationException(
                    "لا توجد باقة افتراضية (Default Plan) في النظام - راجع إعدادات الباقات.");
        }

        /// <summary>
        /// Returns the user's current Subscription, creating one on the
        /// default (free) plan on first access. Never returns an expired
        /// plan's limits - see SendSubscriptionExpiryRemindersCommand for
        /// where an actually-lapsed subscription gets downgraded; this
        /// only fills in the "never subscribed to anything, ever" gap.
        /// </summary>
        public static async Task<Domain.Entities.Subscription> GetOrCreateAsync(
            IUnitOfWork unitOfWork,
            Guid userId,
            CancellationToken cancellationToken)
        {
            var subscription = await unitOfWork.Repository<Domain.Entities.Subscription>()
                .Query()
                .Include(s => s.Plan)
                .SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);

            if (subscription is not null)
            {
                return subscription;
            }

            var defaultPlan = await GetDefaultPlanAsync(unitOfWork, cancellationToken);

            subscription = new Domain.Entities.Subscription
            {
                UserId = userId,
                PlanId = defaultPlan.Id,
                Plan = defaultPlan,
                Status = SubscriptionStatus.Active,
                BillingCycle = BillingCycle.Monthly,
                CurrentPeriodStart = DateTime.UtcNow,
                // The free plan never "expires" on its own - only a paid
                // period that lapses gets downgraded back to it, so its
                // own period end is pushed out far enough to never be
                // picked up by the expiry sweep.
                CurrentPeriodEnd = DateTime.UtcNow.AddYears(100),
            };

            await unitOfWork.Repository<Domain.Entities.Subscription>()
                .AddAsync(subscription, cancellationToken);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return subscription;
        }

        /// <summary>
        /// Throws a ConflictException if creating one more Group would put
        /// <paramref name="userId"/> over their plan's MaxActiveGroups.
        /// Called before a new Group is persisted.
        /// </summary>
        public static async Task EnsureCanCreateGroupAsync(
            IUnitOfWork unitOfWork,
            Guid userId,
            CancellationToken cancellationToken)
        {
            var subscription = await GetOrCreateAsync(unitOfWork, userId, cancellationToken);

            if (subscription.Plan.MaxActiveGroups is not int max)
            {
                return; // unlimited
            }

            var activeGroupsCount = await unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Where(m => m.UserId == userId
                            && m.Role == GroupMemberRole.Owner
                            && m.Status != GroupMemberStatus.Withdrawn
                            && !TerminalGroupStatuses.Contains(m.Group.Status))
                .Select(m => m.GroupId)
                .Distinct()
                .CountAsync(cancellationToken);

            if (activeGroupsCount >= max)
            {
                throw new ConflictException(
                    $"باقتك الحالية ({subscription.Plan.Name}) تسمح بحد أقصى {max} جمعية نشطة. " +
                    "برجاء ترقية اشتراكك لإنشاء جمعيات إضافية.");
            }
        }

        /// <summary>
        /// Throws a ConflictException if adding one more member to
        /// <paramref name="groupId"/> would put the group's owner over
        /// their plan's MaxMembersPerGroup. Called before AddMember/
        /// AcceptInvitation persist a new GroupMember.
        /// </summary>
        public static async Task EnsureCanAddMemberAsync(
            IUnitOfWork unitOfWork,
            Guid groupId,
            CancellationToken cancellationToken)
        {
            var ownerUserId = await unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Where(m => m.GroupId == groupId && m.Role == GroupMemberRole.Owner)
                .Select(m => (Guid?)m.UserId)
                .FirstOrDefaultAsync(cancellationToken);

            if (ownerUserId is null)
            {
                // No Owner record (shouldn't normally happen - every Group
                // gets one at creation) - nothing to gate against.
                return;
            }

            var subscription = await GetOrCreateAsync(unitOfWork, ownerUserId.Value, cancellationToken);

            if (subscription.Plan.MaxMembersPerGroup is not int max)
            {
                return; // unlimited
            }

            var currentMembersCount = await unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .CountAsync(m => m.GroupId == groupId && m.Status != GroupMemberStatus.Withdrawn, cancellationToken);

            if (currentMembersCount >= max)
            {
                throw new ConflictException(
                    $"باقة صاحب الجمعية ({subscription.Plan.Name}) تسمح بحد أقصى {max} عضو لكل جمعية. " +
                    "برجاء ترقية الاشتراك لإضافة أعضاء إضافيين.");
            }
        }
    }
}
