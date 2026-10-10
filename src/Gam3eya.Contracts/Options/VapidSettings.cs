namespace Gam3eya.Contracts.Options;

/// <summary>
/// VAPID (RFC 8292) identifies this server to browsers' push services
/// when sending a Web Push notification - PublicKey is handed to the
/// frontend (see GetVapidPublicKeyQuery) for
/// PushManager.subscribe({ applicationServerKey: ... }), PrivateKey never
/// leaves the API (used by WebPushNotificationService to sign each send).
/// Generate a pair with `npx web-push generate-vapid-keys` - see
/// SECRETS.md.
/// </summary>
public class VapidSettings
{
    public const string SectionName = "Vapid";

    public string PublicKey { get; set; } = string.Empty;
    public string PrivateKey { get; set; } = string.Empty;

    /// <summary>A mailto: or https: URL identifying this server's operator, sent to the push service as required by RFC 8292 (so it can contact you if this integration is misbehaving).</summary>
    public string Subject { get; set; } = "mailto:support@gam3eya.com";
}
