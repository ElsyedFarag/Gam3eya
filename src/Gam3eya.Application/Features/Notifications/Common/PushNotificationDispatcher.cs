using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Notifications.Common
{
    /// <summary>
    /// Enqueues a browser push notification for a user - mirrors
    /// <see cref="ExternalMessageDispatcher"/>'s pattern exactly (adds to
    /// the UnitOfWork, does NOT call SaveChangesAsync - the caller's own
    /// SaveChangesAsync persists it as part of the same atomic
    /// operation) and is likewise a deliberate separate call at each call
    /// site rather than folded into <see cref="NotificationDispatcher"/> -
    /// only time-sensitive notices (something worth surfacing even while
    /// the app/tab is closed) warrant this channel, not every in-app
    /// notification.
    ///
    /// Unlike ExternalMessageDispatcher, this doesn't check for "does the
    /// user have any push subscriptions" here - that's resolved later by
    /// PushNotificationDispatcherBackgroundService at send time (a fresh
    /// lookup, not one captured now), since whether a subscription
    /// exists can change in the time between enqueueing and sending.
    /// </summary>
    public static class PushNotificationDispatcher
    {
        public static async Task EnqueueAsync(
            IUnitOfWork unitOfWork,
            Guid userId,
            string title,
            string body,
            string? url,
            CancellationToken cancellationToken)
        {
            var outboxEntry = new Domain.Entities.PushNotificationOutbox
            {
                UserId = userId,
                Status = PushNotificationStatus.Pending,
                Title = title,
                Body = body,
                Url = url,
            };

            await unitOfWork.Repository<Domain.Entities.PushNotificationOutbox>()
                .AddAsync(outboxEntry, cancellationToken);
        }
    }
}
