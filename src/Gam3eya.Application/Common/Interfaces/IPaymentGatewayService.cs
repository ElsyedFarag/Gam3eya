using System.Text.Json;

namespace Gam3eya.Application.Common.Interfaces;

public record PaymentGatewayIntentionRequest(
    Guid MerchantOrderId,
    decimal Amount,
    string CustomerFirstName,
    string CustomerLastName,
    string CustomerEmail,
    string? CustomerPhone,
    /// <summary>Overrides PaymobOptions:RedirectionUrl for this one checkout - lets different flows
    /// (group-contribution payments vs. subscription purchases) land the browser back on their own
    /// dedicated result page instead of sharing one. Null falls back to the configured default.</summary>
    string? RedirectionUrlOverride = null,
    /// <summary>Offers this one Paymob integration (card / wallet / kiosk ...) instead of the default
    /// PaymobOptions:IntegrationId. Null keeps the default card integration.</summary>
    int? IntegrationIdOverride = null,
    /// <summary>Which member-facing method (Card / MobileWallet / Fawry ...) this checkout is for. Used ONLY to
    /// label log lines and error details - it never changes what is sent to Paymob.</summary>
    string? PaymentMethodLabel = null);

public record PaymentGatewayIntentionResult(string ClientSecret, string CheckoutUrl);

/// <summary>
/// Abstraction over an online payment provider (Paymob today). Kept
/// provider-agnostic at the interface level so a second provider could be
/// added later without touching the Application-layer commands that use
/// this - only a new Infrastructure implementation would be needed.
/// </summary>
public interface IPaymentGatewayService
{
    /// <summary>
    /// Starts a hosted checkout for <paramref name="request"/> and returns
    /// the URL the frontend should send the customer to. Throws if the
    /// provider isn't configured or the call fails - initiating a payment
    /// has no meaningful "partial" outcome.
    /// </summary>
    Task<PaymentGatewayIntentionResult> CreateIntentionAsync(
        PaymentGatewayIntentionRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Verifies that a webhook's "obj" payload was genuinely sent by the
    /// provider and not forged/tampered with, by recomputing its HMAC from
    /// the raw field values and comparing it to <paramref name="receivedHmac"/>.
    /// Must be checked before trusting anything else in the payload.
    /// </summary>
    bool VerifyWebhookSignature(JsonElement transactionObj, string receivedHmac);
}
