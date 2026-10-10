using System.Security.Cryptography;
using System.Text;
using Gam3eya.Contracts.Options;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Infrastructure.PaymentGateway;

/// <summary>
/// Secret-free description of the Paymob configuration that is EFFECTIVE at runtime
/// (appsettings.json, then appsettings.{Environment}.json, then user-secrets, then
/// environment variables - the last one that sets a key wins). "Integration ID/Name does not
/// exist" (HTTP 404) almost always means the effective SecretKey or integration id is not the
/// one you are looking at in the Paymob dashboard, and the effective values are exactly what is
/// hard to see from the outside. Nothing here ever returns or logs a key: only its mode
/// (test/live, taken from the key's own prefix) and a short one-way fingerprint that can be
/// compared with the same fingerprint of the key copied from the dashboard.
///
/// Integration map (single source of truth is WalletTopUpMethods.ResolveIntegrationId):
///   Paymob:IntegrationId         -> "Online Card"    (also group/subscription checkouts)
///   Paymob:WalletIntegrationId   -> "Mobile Wallet"  (Vodafone Cash / Orange / e&amp; / WE - one integration)
///   Paymob:KioskIntegrationId    -> "Kiosk" (Fawry reference code)
///   Paymob:InstapayIntegrationId -> "InstaPay" (0 while Paymob has not enabled it)
/// A Paymob "Cash Collection" integration is NOT used by this application.
/// </summary>
public static class PaymobConfigurationDiagnostics
{
    /// <summary>"test", "live", "unrecognized" or "missing" - decided from the key's prefix only (egy_sk_test_..., egy_pk_live_...).</summary>
    public static string KeyMode(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return "missing";
        }

        if (key.Contains("_test_", StringComparison.OrdinalIgnoreCase))
        {
            return "test";
        }

        if (key.Contains("_live_", StringComparison.OrdinalIgnoreCase))
        {
            return "live";
        }

        return "unrecognized";
    }

    /// <summary>True for Paymob public keys such as egy_pk_test_... / egy_pk_live_... (also the region-less pk_... form).</summary>
    public static bool LooksLikePublicKey(string? key) =>
        !string.IsNullOrWhiteSpace(key)
        && (key.Contains("_pk_", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("pk_", StringComparison.OrdinalIgnoreCase));

    /// <summary>True for Paymob secret keys such as egy_sk_test_... / egy_sk_live_... (also the region-less sk_... form).</summary>
    public static bool LooksLikeSecretKey(string? key) =>
        !string.IsNullOrWhiteSpace(key)
        && (key.Contains("_sk_", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("sk_", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// First 8 hex characters of SHA-256(secret). Not reversible and far too short to help an
    /// attacker, but enough to tell "the key in this process" from "the key on the dashboard":
    /// compute the same thing on the dashboard's key (echo -n KEY | sha256sum | cut -c1-8).
    /// </summary>
    public static string Fingerprint(string? secret)
    {
        if (string.IsNullOrEmpty(secret))
        {
            return "none";
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hash)[..8].ToLowerInvariant();
    }

    /// <summary>Human-readable configuration problems that can be proven from the configuration alone (never contains a secret value).</summary>
    public static IReadOnlyList<string> FindProblems(PaymobOptions options)
    {
        var problems = new List<string>();

        if (string.IsNullOrWhiteSpace(options.SecretKey))
        {
            problems.Add("Paymob:SecretKey is empty.");
        }
        else if (!LooksLikeSecretKey(options.SecretKey))
        {
            problems.Add("Paymob:SecretKey does not look like a Paymob secret key (expected egy_sk_test_... / egy_sk_live_...).");
        }

        if (string.IsNullOrWhiteSpace(options.PublicKey))
        {
            problems.Add("Paymob:PublicKey is empty.");
        }
        else if (!LooksLikePublicKey(options.PublicKey))
        {
            problems.Add(
                "Paymob:PublicKey does not look like a Paymob public key (expected egy_pk_test_... / egy_pk_live_...). " +
                "A long base64 value starting with 'ZXlK' is the legacy API Key, which belongs in Paymob:ApiKey - " +
                "the hosted checkout URL built from it will be rejected by Paymob.");
        }

        var secretMode = KeyMode(options.SecretKey);
        var publicMode = KeyMode(options.PublicKey);

        var bothModesKnown = (secretMode is "test" or "live") && (publicMode is "test" or "live");

        if (bothModesKnown && secretMode != publicMode)
        {
            problems.Add($"Paymob:SecretKey is a {secretMode} key but Paymob:PublicKey is a {publicMode} key - mixing modes is rejected by Paymob.");
        }

        if (string.IsNullOrWhiteSpace(options.HmacSecret))
        {
            problems.Add("Paymob:HmacSecret is empty - every webhook will fail signature verification and no payment will ever be credited.");
        }

        if (options.IntegrationId <= 0)
        {
            problems.Add("Paymob:IntegrationId (Online Card) is not set.");
        }

        // Wallet and Kiosk are both live features (wallet top-up, Fawry reference codes) - unlike
        // InstapayIntegrationId (handled separately in LogEffectiveConfiguration below, as an
        // informational note rather than a problem), 0/missing here is never expected in a
        // working deployment and would surface later as an opaque failure the first time a
        // member tries either payment method, rather than as a clear message at startup.
        if (options.WalletIntegrationId <= 0)
        {
            problems.Add("Paymob:WalletIntegrationId (Mobile Wallet) is not set - wallet top-up by mobile wallet will fail for every member.");
        }

        if (options.KioskIntegrationId <= 0)
        {
            problems.Add("Paymob:KioskIntegrationId (Kiosk/Fawry) is not set - Fawry reference codes will fail for every member.");
        }

        if (!string.Equals(options.Currency, "EGP", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add(
                $"Paymob:Currency is '{options.Currency}'. Every integration on the Egypt account is an EGP integration; " +
                "any other currency is rejected by Paymob and by the wallet's amount check.");
        }

        var configured = new (string Name, int Id)[]
        {
            ("Paymob:IntegrationId (Card)", options.IntegrationId),
            ("Paymob:WalletIntegrationId (Mobile Wallet)", options.WalletIntegrationId),
            ("Paymob:KioskIntegrationId (Kiosk/Fawry)", options.KioskIntegrationId),
            ("Paymob:InstapayIntegrationId (InstaPay)", options.InstapayIntegrationId),
        }
        .Where(x => x.Id > 0)
        .ToArray();

        foreach (var group in configured.GroupBy(x => x.Id).Where(g => g.Count() > 1))
        {
            problems.Add(
                $"Integration id {group.Key} is used by more than one payment method ({string.Join(", ", group.Select(x => x.Name))}). " +
                "Each method must point at its own integration.");
        }

        return problems;
    }

    /// <summary>Writes one summary line (plus one line per problem) at application start.</summary>
    public static void LogEffectiveConfiguration(PaymobOptions options, ILogger logger)
    {
        logger.LogInformation(
            "[Paymob] Effective configuration: BaseUrl={BaseUrl} Currency={Currency} SecretKeyMode={SecretKeyMode} " +
            "SecretKeyFingerprint={SecretKeyFingerprint} PublicKeyMode={PublicKeyMode} HasHmacSecret={HasHmacSecret} HasApiKey={HasApiKey} " +
            "CardIntegrationId={CardIntegrationId} MobileWalletIntegrationId={MobileWalletIntegrationId} " +
            "KioskIntegrationId={KioskIntegrationId} InstapayIntegrationId={InstapayIntegrationId} " +
            "NotificationUrl={NotificationUrl} RedirectionUrl={RedirectionUrl}",
            options.BaseUrl,
            options.Currency,
            KeyMode(options.SecretKey),
            Fingerprint(options.SecretKey),
            KeyMode(options.PublicKey),
            !string.IsNullOrWhiteSpace(options.HmacSecret),
            !string.IsNullOrWhiteSpace(options.ApiKey),
            options.IntegrationId,
            options.WalletIntegrationId,
            options.KioskIntegrationId,
            options.InstapayIntegrationId,
            options.NotificationUrl,
            options.RedirectionUrl);

        foreach (var problem in FindProblems(options))
        {
            logger.LogWarning("[Paymob] Configuration problem: {Problem}", problem);
        }

        if (options.InstapayIntegrationId <= 0)
        {
            // Informational, not a "problem": expected to be 0 until Paymob enables InstaPay
            // on this account (see class doc comment) - unlike WalletIntegrationId/KioskIntegrationId,
            // which FindProblems above does warn about, because those two are always expected
            // to be configured in a working deployment.
            logger.LogInformation(
                "[Paymob] Paymob:InstapayIntegrationId is 0 - InstaPay is not enabled on this account yet, so InstaPay top-ups are unavailable. This is expected until Paymob turns it on.");
        }
    }
}
