using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Notifications.Commands.SendPendingPushNotifications
{
    /// <summary>
    /// System-triggered sweep, not a user action - same shape as
    /// SendPendingExternalMessagesCommand, including the batch size and
    /// retry-then-give-up policy. The one real difference: a single
    /// outbox row can fan out to several PushSubscription rows (one user,
    /// several devices), each of which succeeds/expires independently -
    /// see <see cref="DeliverToAllSubscriptionsAsync"/>.
    /// </summary>
    public record SendPendingPushNotificationsCommand : IRequest<int>;

    public class SendPendingPushNotificationsCommandHandler
        : IRequestHandler<SendPendingPushNotificationsCommand, int>
    {
        private const int MaxAttempts = 3;
        private const int BatchSize = 50;

        private readonly IUnitOfWork _unitOfWork;
        private readonly IPushNotificationService _pushService;

        public SendPendingPushNotificationsCommandHandler(
            IUnitOfWork unitOfWork,
            IPushNotificationService pushService)
        {
            _unitOfWork = unitOfWork;
            _pushService = pushService;
        }

        public async Task<int> Handle(
            SendPendingPushNotificationsCommand request,
            CancellationToken cancellationToken)
        {
            var repo = _unitOfWork.Repository<Domain.Entities.PushNotificationOutbox>();

            var pending = await repo.Query()
                .Where(m => m.Status == PushNotificationStatus.Pending)
                .OrderBy(m => m.CreatedAt)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            var sentCount = 0;

            foreach (var outboxEntry in pending)
            {
                outboxEntry.AttemptCount++;

                var delivered = await DeliverToAllSubscriptionsAsync(outboxEntry, cancellationToken);

                // "Delivered" here means "we successfully reached at
                // least one of the user's devices, or the user currently
                // has none registered" - either way there is nothing
                // left to retry, unlike a genuine send failure against an
                // existing subscription.
                if (delivered)
                {
                    outboxEntry.Status = PushNotificationStatus.Sent;
                    outboxEntry.SentAt = DateTime.UtcNow;
                    outboxEntry.LastError = null;
                    sentCount++;
                }
                else if (outboxEntry.AttemptCount >= MaxAttempts)
                {
                    outboxEntry.Status = PushNotificationStatus.Failed;
                }

                // Otherwise stays Pending - retried on a later sweep.

                repo.Update(outboxEntry);
            }

            if (pending.Count > 0)
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return sentCount;
        }

        private async Task<bool> DeliverToAllSubscriptionsAsync(
            Domain.Entities.PushNotificationOutbox outboxEntry,
            CancellationToken cancellationToken)
        {
            var subscriptionRepo = _unitOfWork.Repository<Domain.Entities.PushSubscription>();

            var subscriptions = await subscriptionRepo.Query()
                .Where(s => s.UserId == outboxEntry.UserId)
                .ToListAsync(cancellationToken);

            if (subscriptions.Count == 0)
            {
                // Nothing subscribed (never opted in, or unsubscribed
                // since this was queued) - not a failure, just nothing to
                // deliver to.
                return true;
            }

            var anySucceeded = false;
            var lastError = (string?)null;

            foreach (var subscription in subscriptions)
            {
                var result = await _pushService.SendAsync(
                    subscription.Endpoint,
                    subscription.P256dh,
                    subscription.Auth,
                    outboxEntry.Title,
                    outboxEntry.Body,
                    outboxEntry.Url,
                    cancellationToken);

                if (result.Success)
                {
                    anySucceeded = true;
                }
                else
                {
                    lastError = Truncate(result.ErrorMessage);

                    if (result.SubscriptionExpired)
                    {
                        // The browser's push service itself confirmed
                        // this endpoint no longer exists (410 Gone/404) -
                        // nothing will ever succeed against it again, so
                        // remove it now rather than let every future
                        // notification to this user keep re-discovering
                        // the same dead subscription.
                        subscriptionRepo.Remove(subscription);
                    }
                }
            }

            if (!anySucceeded)
            {
                outboxEntry.LastError = lastError;
            }

            return anySucceeded;
        }

        private static string? Truncate(string? value)
            => value is { Length: > 500 } ? value[..500] : value;
    }
}
