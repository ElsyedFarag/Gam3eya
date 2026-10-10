using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;

namespace Gam3eya.Application.Features.Notifications.Common
{
    /// <summary>
    /// A notification belongs to exactly one user. Scoping every lookup by
    /// UserId as well as Id (rather than trusting the route's {id} alone)
    /// keeps one user from reading or marking another user's notification
    /// just by guessing its Guid - same IDOR-safe shape as the other
    /// LookupGuards, but here "scope" is the caller's own UserId instead
    /// of a GroupId.
    /// </summary>
    public static class NotificationLookupGuard
    {
        public static async Task<Domain.Entities.Notification> GetOwnAsync(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            Guid notificationId,
            CancellationToken cancellationToken)
        {
            var userId = currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var notification = await unitOfWork.Repository<Domain.Entities.Notification>()
                .SingleOrDefaultAsync(
                    n => n.Id == notificationId && n.UserId == userId,
                    cancellationToken);

            return notification ?? throw new NotFoundException("Notification", notificationId);
        }
    }
}
