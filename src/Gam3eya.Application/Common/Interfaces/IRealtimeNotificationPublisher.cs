namespace Gam3eya.Application.Common.Interfaces;

/// <summary>What the browser is told the instant a notification is saved.</summary>
public sealed record RealtimeNotification(
    Guid Id,
    Guid UserId,
    string Title,
    string Message,
    string Type,
    DateTime CreatedAt);

/// <summary>
/// Pushes freshly-saved notifications to the recipients' open browser tabs.
/// Delivery is strictly best-effort and additive: the Notification row (and
/// the polling fallback on the client) remain the source of truth, so an
/// implementation may drop a message but must never throw into the save that
/// triggered it.
/// </summary>
public interface IRealtimeNotificationPublisher
{
    Task PublishAsync(IReadOnlyList<RealtimeNotification> notifications, CancellationToken cancellationToken);
}
