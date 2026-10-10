namespace Gam3eya.Contracts.Options;

/// <summary>
/// See src/Gam3eya.API/SECRETS.md - SecretKey and HmacSecret are real
/// credentials and must come from User Secrets/environment variables in
/// every environment, never from appsettings.json.
/// </summary>
public class PaymobOptions
{
    public const string SectionName = "Paymob";

    /// <summary>Paymob "Secret Key" (starts with sk_) - authenticates our server-to-server calls. Get it from Paymob Dashboard > Developers > Payment Integrations.</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>
    /// Paymob "Public Key" (egy_pk_test_... / egy_pk_live_...) - safe to expose to the browser; used only to build the
    /// checkout URL. It is NOT the long base64 "API Key" (starts with ZXlK...), and its test/live mode must match SecretKey's.
    /// </summary>
    public string PublicKey { get; set; } = string.Empty;

    /// <summary>HMAC secret used to verify that a webhook actually came from Paymob and wasn't tampered with. Get it from Dashboard > Developers > Payment Integrations > HMAC.</summary>
    public string HmacSecret { get; set; } = string.Empty;

    /// <summary>
    /// Paymob's legacy "API Key" (Dashboard > Settings > Account Info) - a real credential, User
    /// Secrets/environment variable only. Needed ONLY for the in-app mobile-wallet (SMS) and
    /// Fawry-reference screens, which use Paymob's direct Accept API (auth token -> order ->
    /// payment key -> pay). Leave empty and those two methods simply fall back to Paymob's
    /// hosted checkout page.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Integration ID of the "Online Card" integration (Dashboard > Developers > Payment Integrations) - what subscription
    /// checkouts use and the wallet top-up "card" option. Must belong to the same Paymob account and Test/Live mode as SecretKey.
    /// </summary>
    public int IntegrationId { get; set; }

    // =====================================================
    // Extra wallet top-up methods. Each is a SEPARATE integration created in
    // the Paymob dashboard (Developers > Payment Integrations) - 0 (the
    // default) means "not set up", and that method is then simply not
    // offered (see WalletTopUpMethods).
    //
    // NOTE: Paymob only honours the intention's notification_url for
    // *card* integrations. For each integration below, set its
    // "Transaction processed callback" in the Paymob dashboard to the same
    // webhook URL as NotificationUrl, or the top-up will never be credited.
    // =====================================================

    /// <summary>
    /// Integration ID of Paymob's "Mobile Wallet" integration - one integration covers Vodafone Cash, Orange Cash, e&amp; money and WE Pay
    /// (the network is worked out from the wallet phone number). This is NOT the "Cash Collection" integration.
    /// </summary>
    public int WalletIntegrationId { get; set; }

    /// <summary>Integration ID of Paymob's "Kiosk" integration (pay with a reference number at a Fawry outlet).</summary>
    public int KioskIntegrationId { get; set; }

    /// <summary>Integration ID of Paymob's InstaPay integration. Paymob lists InstaPay as "coming soon" in Egypt - leave 0 until it is enabled on your account.</summary>
    public int InstapayIntegrationId { get; set; }

    /// <summary>Egypt production is https://accept.paymob.com; use Paymob's sandbox base URL while testing.</summary>
    public string BaseUrl { get; set; } = "https://accept.paymob.com";

    public string Currency { get; set; } = "EGP";

    /// <summary>Absolute URL Paymob POSTs the transaction-processed webhook to - must be publicly reachable, so it can't be localhost outside of a tunnel (ngrok, etc.) while developing.</summary>
    public string NotificationUrl { get; set; } = string.Empty;

    /// <summary>Where the customer's browser is redirected after paying - a page in the frontend, not the API.</summary>
    public string RedirectionUrl { get; set; } = string.Empty;

}
