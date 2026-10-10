using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Infrastructure.Messaging;

/// <summary>
/// Talks to Twilio's Messages REST API directly over HttpClient (Basic
/// Auth with AccountSid/AuthToken) rather than pulling in the Twilio SDK
/// NuGet package - the API surface this project needs is one endpoint, and
/// avoiding the SDK keeps this consistent with how PaymobPaymentGatewayService
/// talks to Paymob.
/// https://www.twilio.com/docs/messaging/api/message-resource
/// </summary>
public class TwilioMessagingService : IMessagingService
{
    private readonly HttpClient _httpClient;
    private readonly TwilioOptions _options;
    private readonly ILogger<TwilioMessagingService> _logger;

    public TwilioMessagingService(
        HttpClient httpClient,
        IOptions<TwilioOptions> options,
        ILogger<TwilioMessagingService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public Task<MessagingSendResult> SendWhatsAppAsync(
        string toPhoneNumber,
        string message,
        CancellationToken cancellationToken)
        => SendAsync(_options.WhatsAppFromNumber, $"whatsapp:{NormalizeE164(toPhoneNumber)}", message, "WhatsApp", cancellationToken);

    public Task<MessagingSendResult> SendSmsAsync(
        string toPhoneNumber,
        string message,
        CancellationToken cancellationToken)
        => SendAsync(_options.SmsFromNumber, NormalizeE164(toPhoneNumber), message, "SMS", cancellationToken);

    private async Task<MessagingSendResult> SendAsync(
        string from,
        string to,
        string message,
        string channelLabel,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.AccountSid)
            || string.IsNullOrWhiteSpace(_options.AuthToken)
            || string.IsNullOrWhiteSpace(from))
        {
            // Not configured - fail the individual send rather than
            // throwing, so a deployment without Twilio set up simply never
            // delivers external messages instead of crashing the sweep.
            return new MessagingSendResult(false, null, $"{channelLabel} غير مُفعّل على هذا السيرفر.");
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/2010-04-01/Accounts/{_options.AccountSid}/Messages.json");

        var authBytes = Encoding.UTF8.GetBytes($"{_options.AccountSid}:{_options.AuthToken}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(authBytes));

        request.Content = new FormUrlEncodedContent(
        [
            new KeyValuePair<string, string>("To", to),
            new KeyValuePair<string, string>("From", from),
            new KeyValuePair<string, string>("Body", message),
        ]);

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var sid = TryReadStringProperty(body, "sid");
                return new MessagingSendResult(true, sid, null);
            }

            var errorMessage = TryReadStringProperty(body, "message") ?? $"HTTP {(int)response.StatusCode}";
            _logger.LogWarning(
                "Twilio {Channel} send failed with status {StatusCode}: {Body}",
                channelLabel,
                (int)response.StatusCode,
                body);

            return new MessagingSendResult(false, null, errorMessage);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Twilio {Channel} send threw an exception.", channelLabel);
            return new MessagingSendResult(false, null, ex.Message);
        }
    }

    /// <summary>Best-effort E.164 normalization - trims whitespace and ensures a leading "+". Does not guess a country code for a number that has none; Twilio will simply reject it, which surfaces as a normal failed-send.</summary>
    private static string NormalizeE164(string phoneNumber)
    {
        var trimmed = phoneNumber.Trim();
        return trimmed.StartsWith('+') ? trimmed : $"+{trimmed}";
    }

    private static string? TryReadStringProperty(string json, string propertyName)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.TryGetProperty(propertyName, out var value)
                ? value.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
