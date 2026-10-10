namespace Gam3eya.Application.Common.Interfaces;

public record MessagingSendResult(bool Success, string? ProviderMessageId, string? ErrorMessage);

/// <summary>
/// Abstraction over a WhatsApp/SMS provider (Twilio today). Kept
/// provider-agnostic at the interface level for the same reason as
/// <see cref="IPaymentGatewayService"/> - a second provider could be added
/// later without touching the Application-layer code that calls this.
/// </summary>
public interface IMessagingService
{
    /// <summary>Sends a WhatsApp message. Never throws for a provider-side failure (declined number, opted out, etc.) - that's reported via <see cref="MessagingSendResult.Success"/> so the caller can fall back to SMS.</summary>
    Task<MessagingSendResult> SendWhatsAppAsync(
        string toPhoneNumber,
        string message,
        CancellationToken cancellationToken);

    Task<MessagingSendResult> SendSmsAsync(
        string toPhoneNumber,
        string message,
        CancellationToken cancellationToken);
}
