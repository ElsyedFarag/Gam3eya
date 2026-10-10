using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// Outbox row for a browser push notification: created synchronously (a
/// cheap DB insert) whenever a handler wants a notification to reach a
/// user even when the app/tab isn't open, and delivered later by
/// PushNotificationDispatcherBackgroundService - same decoupling
/// reasoning as ExternalMessage (a push-service outage should never be
/// able to roll back the business operation that triggered it).
///
/// Unlike ExternalMessage, this targets a *user* rather than one
/// specific channel destination - PushSubscriptionDispatcher fans this
/// out to every one of that user's current PushSubscription rows at
/// send time (fetched fresh, not captured at enqueue time), since a
/// user's set of subscribed devices can change between when this was
/// queued and when the sweep runs.
/// </summary>
public class PushNotificationOutbox : BaseAuditableEntity
{
    public Guid UserId { get; set; }
    public PushNotificationStatus Status { get; set; } = PushNotificationStatus.Pending;

    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;

    /// <summary>Relative in-app path to open (e.g. "/installments/upcoming") when the notification is clicked - see the service worker's notificationclick handler.</summary>
    public string? Url { get; set; }

    public int AttemptCount { get; set; }
    public string? LastError { get; set; }
    public DateTime? SentAt { get; set; }

    public ApplicationUser User { get; set; } = null!;
}
