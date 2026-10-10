namespace Gam3eya.Application.Common.Interfaces;

public record PushSendResult(bool Success, bool SubscriptionExpired, string? ErrorMessage);

/// <summary>
/// Abstraction over sending one Web Push message to one already-known
/// subscription (RFC 8030/8291 - encryption and VAPID auth are the
/// implementation's job, not the caller's). Kept provider-agnostic at
/// the interface level for the same reason as
/// <c>IMessagingService</c>/<c>IPaymentGatewayService</c> - Web Push
/// itself is a browser/OS-level standard (no "provider" to swap in the
/// way Twilio or Paymob are), but the concrete implementation still
/// lives in Infrastructure, e.g. behind whichever push-sending library
/// is in use.
/// </summary>
public interface IPushNotificationService
{
    /// <summary>
    /// Never throws for a provider/subscription-side failure - reported
    /// via <see cref="PushSendResult"/> instead, so the caller can
    /// distinguish "the subscription is gone, stop sending to it" from
    /// "transient failure, fine to retry later".
    /// </summary>
    Task<PushSendResult> SendAsync(
        string endpoint,
        string p256dh,
        string auth,
        string title,
        string body,
        string? url,
        CancellationToken cancellationToken);
}
