using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Notifications.Common
{
    /// <summary>
    /// Centralizes creating <see cref="Domain.Entities.Notification"/> rows
    /// so every Business Operation that should notify a user (invitation
    /// sent/accepted, payment recorded, payout paid, etc.) does it the same
    /// way, instead of each handler hand-rolling entity construction. Mirrors
    /// <c>GroupAuditLogger</c>'s pattern: adds to the UnitOfWork but does NOT
    /// call SaveChangesAsync - the calling handler's own SaveChangesAsync
    /// persists it as part of the same atomic operation.
    /// </summary>
    public static class NotificationDispatcher
    {
        public static async Task NotifyAsync(
            IUnitOfWork unitOfWork,
            Guid userId,
            string title,
            string message,
            NotificationType type,
            CancellationToken cancellationToken)
        {
            var notification = new Domain.Entities.Notification
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Title = title,
                Message = message,
                Type = type,
                IsRead = false,
            };

            await unitOfWork.Repository<Domain.Entities.Notification>()
                .AddAsync(notification, cancellationToken);
        }

        /// <summary>
        /// Same notification content fanned out to several users at once -
        /// e.g. every active member of a group when it's activated.
        /// </summary>
        public static async Task NotifyManyAsync(
            IUnitOfWork unitOfWork,
            IEnumerable<Guid> userIds,
            string title,
            string message,
            NotificationType type,
            CancellationToken cancellationToken)
        {
            foreach (var userId in userIds.Distinct())
            {
                await NotifyAsync(unitOfWork, userId, title, message, type, cancellationToken);
            }
        }
    }
}
