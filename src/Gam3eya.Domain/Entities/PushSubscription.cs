using Gam3eya.Domain.Common;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// One row per browser/device that has granted notification permission
/// and registered a Web Push subscription (see
/// PushManager.subscribe() on the frontend) - a user can have several
/// (phone + laptop, or two different browsers). Endpoint is the value
/// the browser's push service assigns that subscription; it's what
/// makes it unique, not UserId, since the same physical browser
/// subscription could theoretically be re-pointed at a different user
/// (shared computer, different login) without the old row being cleaned
/// up first - see SubscribeToPushCommandHandler's upsert-by-endpoint logic.
/// </summary>
public class PushSubscription : BaseAuditableEntity
{
    public Guid UserId { get; set; }

    public string Endpoint { get; set; } = string.Empty;

    /// <summary>Public key used to encrypt the payload (RFC 8291), base64url-encoded, from PushSubscription.getKey('p256dh') on the frontend.</summary>
    public string P256dh { get; set; } = string.Empty;

    /// <summary>Auth secret used to encrypt the payload, base64url-encoded, from PushSubscription.getKey('auth') on the frontend.</summary>
    public string Auth { get; set; } = string.Empty;

    /// <summary>Best-effort label for the admin/user to tell subscriptions apart (e.g. "Chrome on Windows") - never parsed or relied on for logic.</summary>
    public string? UserAgent { get; set; }

    public ApplicationUser User { get; set; } = null!;
}
