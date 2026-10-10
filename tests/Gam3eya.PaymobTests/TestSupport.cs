using System.Net;
using System.Text;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Options;
using Gam3eya.Infrastructure.PaymentGateway;
using Microsoft.Extensions.Logging;

namespace Gam3eya.PaymobTests;

/// <summary>An HttpMessageHandler that records what was sent and answers with whatever the test says.</summary>
internal sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _respond;

    public FakeHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) =>
        _respond = respond;

    public int CallCount { get; private set; }
    public HttpMethod? LastMethod { get; private set; }
    public string? LastPath { get; private set; }
    public string? LastAuthScheme { get; private set; }
    public string? LastAuthParameter { get; private set; }
    public string? LastRequestBody { get; private set; }

    public static FakeHttpHandler Json(HttpStatusCode status, string body) =>
        new((_, _) => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        }));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        CallCount++;
        LastMethod = request.Method;
        LastPath = request.RequestUri?.AbsolutePath;
        LastAuthScheme = request.Headers.Authorization?.Scheme;
        LastAuthParameter = request.Headers.Authorization?.Parameter;
        LastRequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);

        return await _respond(request, cancellationToken);
    }
}

/// <summary>Captures every formatted log line so tests can assert on what was (and was not) logged.</summary>
internal sealed class ListLogger<T> : ILogger<T>
{
    public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = new();

    public string AllText =>
        string.Join("\n", Entries.Select(e => e.Message + (e.Exception is null ? string.Empty : "\n" + e.Exception)));

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter) =>
        Entries.Add((logLevel, formatter(state, exception), exception));
}

/// <summary>
/// Dummy credentials only - none of these values is real. Integration ids are the ones on the
/// Paymob Test dashboard (Online Card, Mobile Wallet, and the account's other integration that the
/// app treats as Kiosk/Fawry); 5814469 is Cash Collection and must never be used.
/// </summary>
internal static class TestData
{
    public const int CardIntegrationId = 5769181;
    public const int MobileWalletIntegrationId = 5814467;
    public const int KioskIntegrationId = 5934733;
    public const int CashCollectionIntegrationId = 5814469;

    public static readonly string SecretKey = "egy_sk_test_" + new string('a', 64);
    public static readonly string PublicKey = "egy_pk_test_" + new string('b', 64);
    public const string HmacSecret = "DUMMYHMACSECRETFORTESTS0123456789";
    public const string ApiKey = "ZXlKZHVtbXlBcGlLZXlGb3JUZXN0c09ubHk";

    public static PaymobOptions ValidOptions() => new()
    {
        SecretKey = SecretKey,
        PublicKey = PublicKey,
        HmacSecret = HmacSecret,
        IntegrationId = CardIntegrationId,
        WalletIntegrationId = MobileWalletIntegrationId,
        KioskIntegrationId = KioskIntegrationId,
        InstapayIntegrationId = 0,
        BaseUrl = "https://accept.paymob.com",
        Currency = "EGP",
        NotificationUrl = "https://api.example.com/api/v1/payments/gateway/paymob/webhook",
        RedirectionUrl = "https://app.example.com/wallet",
    };

    public static PaymobPaymentGatewayService CreateService(
        FakeHttpHandler handler,
        ListLogger<PaymobPaymentGatewayService> logger,
        PaymobOptions? options = null,
        TimeSpan? timeout = null)
    {
        var http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://accept.paymob.com"),
            Timeout = timeout ?? TimeSpan.FromSeconds(30),
        };

        return new PaymobPaymentGatewayService(
            http,
            Microsoft.Extensions.Options.Options.Create(options ?? ValidOptions()),
            logger);
    }

    public static PaymentGatewayIntentionRequest Request(
        int? integrationId = CardIntegrationId,
        string? label = "Card",
        decimal amount = 100m) =>
        new(
            Guid.NewGuid(),
            amount,
            "Test",
            "User",
            "user@example.com",
            "01000000000",
            RedirectionUrlOverride: "https://app.example.com/wallet",
            IntegrationIdOverride: integrationId,
            PaymentMethodLabel: label);
}
