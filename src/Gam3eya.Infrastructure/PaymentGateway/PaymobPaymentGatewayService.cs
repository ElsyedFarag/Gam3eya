using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Common;
using Gam3eya.Contracts.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Infrastructure.PaymentGateway;

/// <summary>
/// Talks to Paymob's v1 Intentions API (https://developers.paymob.com) to
/// start a hosted checkout, and independently verifies the HMAC on
/// Paymob's "transaction processed" webhook so a forged callback can never
/// be mistaken for a real payment.
///
/// The HMAC field list/order below is Paymob's own documented contract
/// (https://developers.paymob.com/paymob-docs/developers/webhook-callbacks-and-hmac)
/// - it is NOT something we chose, and must not be reordered even though
/// it looks arbitrary. If this stops matching Paymob's actual behavior,
/// every real webhook will fail verification loudly (see the log line in
/// <see cref="VerifyWebhookSignature"/>) rather than silently accepting
/// forged ones, so a mismatch surfaces immediately in production logs
/// instead of as a silent security hole.
/// </summary>
public class PaymobPaymentGatewayService : IPaymentGatewayService
{
    // Order matters - this is Paymob's documented HMAC concatenation
    // order for the transaction-processed callback, not alphabetical and
    // not the JSON payload's own field order.
    private static readonly string[] HmacFieldOrder =
    [
        "amount_cents",
        "created_at",
        "currency",
        "error_occured",
        "has_parent_transaction",
        "id",
        "integration_id",
        "is_3d_secure",
        "is_auth",
        "is_capture",
        "is_refunded",
        "is_standalone_payment",
        "is_voided",
        "order.id",
        "owner",
        "pending",
        "source_data.pan",
        "source_data.sub_type",
        "source_data.type",
        "success"
    ];

    private readonly HttpClient _httpClient;
    private readonly PaymobOptions _options;
    private readonly ILogger<PaymobPaymentGatewayService> _logger;

    public PaymobPaymentGatewayService(
        HttpClient httpClient,
        IOptions<PaymobOptions> options,
        ILogger<PaymobPaymentGatewayService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    private const string IntentionPath = "/v1/intention/";

    /// <summary>
    /// The only message an end user ever sees when Paymob is unreachable or refuses to open a
    /// checkout. Provider details (status, body, integration id) go to the logs and to the
    /// InnerException - ASP.NET's exception handling never serializes InnerException to the client.
    /// </summary>
    private const string InitiationFailedMessage =
        "تعذر بدء عملية الدفع الإلكتروني حاليًا. برجاء المحاولة لاحقًا أو استخدام وسيلة دفع أخرى.";

    private const int MaxLoggedResponseChars = 1000;

    public async Task<PaymentGatewayIntentionResult> CreateIntentionAsync(
        PaymentGatewayIntentionRequest request,
        CancellationToken cancellationToken)
    {
        var integrationId = request.IntegrationIdOverride ?? _options.IntegrationId;
        var paymentMethod = !string.IsNullOrWhiteSpace(request.PaymentMethodLabel)
            ? request.PaymentMethodLabel
            : request.IntegrationIdOverride is null ? "Card" : "Unspecified";

        EnsureConfigured(integrationId, paymentMethod);

        var amountCents = MoneyConversion.ToPaymobAmountCents(request.Amount);

        if (amountCents <= 0)
        {
            throw new ArgumentException("قيمة الدفع غير صالحة.");
        }

        var call = new IntentionCallContext(
            paymentMethod,
            integrationId,
            request.Amount,
            amountCents,
            _options.Currency,
            request.MerchantOrderId);

        WarnIfNotificationUrlLooksWrong();
        LogConfigurationProblems();

        var payload = new PaymobIntentionRequest
        {
            Amount = amountCents,
            Currency = _options.Currency,
            PaymentMethods = [integrationId],
            SpecialReference = request.MerchantOrderId.ToString(),
            NotificationUrl = string.IsNullOrWhiteSpace(_options.NotificationUrl) ? null : _options.NotificationUrl,
            RedirectionUrl = string.IsNullOrWhiteSpace(request.RedirectionUrlOverride)
                ? (string.IsNullOrWhiteSpace(_options.RedirectionUrl) ? null : _options.RedirectionUrl)
                : request.RedirectionUrlOverride,
            BillingData = new PaymobBillingData
            {
                FirstName = request.CustomerFirstName,
                LastName = request.CustomerLastName,
                Email = request.CustomerEmail,
                PhoneNumber = string.IsNullOrWhiteSpace(request.CustomerPhone) ? "NA" : request.CustomerPhone,
                Apartment = "NA",
                Floor = "NA",
                Street = "NA",
                Building = "NA",
                City = "NA",
                State = "NA",
                Country = "EG",
            },
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, IntentionPath)
        {
            Content = JsonContent.Create(payload, options: JsonOptions),
        };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Token", _options.SecretKey);

        using var response = await SendIntentionRequestAsync(httpRequest, call, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            var keyMode = PaymobConfigurationDiagnostics.KeyMode(_options.SecretKey);
            var keyFingerprint = PaymobConfigurationDiagnostics.Fingerprint(_options.SecretKey);

            // Everything needed to diagnose a rejected checkout, and nothing secret: the key is
            // identified only by its mode and a short one-way fingerprint, never by its value.
            _logger.LogError(
                "[Paymob] Payment initiation failed. HttpStatus={StatusCode} PaymentMethod={PaymentMethod} IntegrationId={IntegrationId} " +
                "Currency={Currency} Amount={Amount} AmountCents={AmountCents} MerchantOrderId={MerchantOrderId} Endpoint={Endpoint} " +
                "SecretKeyMode={SecretKeyMode} SecretKeyFingerprint={SecretKeyFingerprint} PaymobResponse={PaymobResponse}",
                (int)response.StatusCode,
                call.PaymentMethod,
                call.IntegrationId,
                call.Currency,
                call.Amount,
                call.AmountCents,
                call.MerchantOrderId,
                DescribeEndpoint(),
                keyMode,
                keyFingerprint,
                Truncate(errorBody));

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                _logger.LogError(
                    "[Paymob] HTTP 404 on the intention endpoint means Paymob does not know IntegrationId={IntegrationId} under the account " +
                    "that owns the configured secret key (mode={SecretKeyMode}, fingerprint={SecretKeyFingerprint}). Check that (1) this id is listed " +
                    "in Dashboard > Developers > Payment Integrations of THAT account and in the same Test/Live mode, (2) no user-secret or " +
                    "environment variable overrides Paymob:SecretKey or the integration id (run: dotnet user-secrets list), and (3) the " +
                    "integration is switched on.",
                    call.IntegrationId,
                    keyMode,
                    keyFingerprint);
            }

            throw new InvalidOperationException(
                InitiationFailedMessage,
                new Exception(
                    $"Paymob {(int)response.StatusCode} {response.StatusCode} " +
                    $"(PaymentMethod={call.PaymentMethod}, IntegrationId={call.IntegrationId}, Currency={call.Currency}, " +
                    $"AmountCents={call.AmountCents}, SecretKeyMode={keyMode}): {Truncate(errorBody)}"));
        }

        var result = await response.Content.ReadFromJsonAsync<PaymobIntentionResponse>(JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("استجابة غير متوقعة من بوابة الدفع.");

        if (string.IsNullOrWhiteSpace(result.ClientSecret))
        {
            throw new InvalidOperationException("استجابة غير متوقعة من بوابة الدفع.");
        }

        var checkoutUrl =
            $"{_options.BaseUrl.TrimEnd('/')}/unifiedcheckout/?publicKey={Uri.EscapeDataString(_options.PublicKey)}" +
            $"&clientSecret={Uri.EscapeDataString(result.ClientSecret)}";

        // MerchantOrderId only - never the client secret, keys or billing data.
        _logger.LogInformation(
            "[Paymob] Intention created PaymentMethod={PaymentMethod} IntegrationId={IntegrationId} MerchantOrderId={MerchantOrderId} " +
            "Amount={Amount} AmountCents={AmountCents} Currency={Currency}",
            call.PaymentMethod,
            call.IntegrationId,
            call.MerchantOrderId,
            call.Amount,
            call.AmountCents,
            call.Currency);

        return new PaymentGatewayIntentionResult(result.ClientSecret, checkoutUrl);
    }

    /// <summary>
    /// Sends the intention request and turns "Paymob never answered" (HttpClient timeout, DNS/TLS/
    /// connection failure) into the same user-safe failure as an HTTP error - with the details
    /// logged. A cancellation requested by the caller (browser went away) is deliberately left
    /// alone and propagates as an OperationCanceledException.
    /// </summary>
    private async Task<HttpResponseMessage> SendIntentionRequestAsync(
        HttpRequestMessage httpRequest,
        IntentionCallContext call,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _httpClient.SendAsync(httpRequest, cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(
                "[Paymob] Payment initiation timed out after {TimeoutSeconds}s. PaymentMethod={PaymentMethod} IntegrationId={IntegrationId} " +
                "Currency={Currency} Amount={Amount} MerchantOrderId={MerchantOrderId} Endpoint={Endpoint}",
                _httpClient.Timeout.TotalSeconds,
                call.PaymentMethod,
                call.IntegrationId,
                call.Currency,
                call.Amount,
                call.MerchantOrderId,
                DescribeEndpoint());

            throw new InvalidOperationException(
                InitiationFailedMessage,
                new TimeoutException($"Paymob did not answer POST {IntentionPath} within {_httpClient.Timeout.TotalSeconds:0}s."));
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(
                ex,
                "[Paymob] Payment initiation could not reach Paymob. PaymentMethod={PaymentMethod} IntegrationId={IntegrationId} " +
                "Currency={Currency} Amount={Amount} MerchantOrderId={MerchantOrderId} Endpoint={Endpoint}",
                call.PaymentMethod,
                call.IntegrationId,
                call.Currency,
                call.Amount,
                call.MerchantOrderId,
                DescribeEndpoint());

            throw new InvalidOperationException(InitiationFailedMessage, ex);
        }
    }

    private string DescribeEndpoint() =>
        $"{_httpClient.BaseAddress?.GetLeftPart(UriPartial.Authority)}{IntentionPath}";

    private static string Truncate(string value) =>
        value.Length <= MaxLoggedResponseChars ? value : value[..MaxLoggedResponseChars] + "...(truncated)";

    private void LogConfigurationProblems()
    {
        foreach (var problem in PaymobConfigurationDiagnostics.FindProblems(_options))
        {
            _logger.LogWarning("[Paymob] Configuration problem: {Problem}", problem);
        }
    }

    public bool VerifyWebhookSignature(JsonElement transactionObj, string receivedHmac)
    {
        if (string.IsNullOrWhiteSpace(_options.HmacSecret))
        {
            // Every real callback would fail from here on - say so loudly
            // instead of failing silently.
            _logger.LogError("Paymob HMAC verification failed - Paymob:HmacSecret is not configured on this server.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(receivedHmac))
        {
            _logger.LogWarning("Paymob HMAC verification failed - the callback carried no hmac value.");
            return false;
        }

        var concatenated = new StringBuilder();

        foreach (var field in HmacFieldOrder)
        {
            concatenated.Append(ReadFieldAsHmacString(transactionObj, field));
        }

        var computedHmac = ComputeHmacSha512Hex(concatenated.ToString(), _options.HmacSecret);

        var isValid = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(computedHmac.ToLowerInvariant()),
            Encoding.UTF8.GetBytes(receivedHmac.Trim().ToLowerInvariant()));

        if (!isValid)
        {
            // Diagnostics only: which of the 20 signed fields were empty
            // (names, not values) and the payload's numeric transaction id.
            // Never the secret, the computed/received HMAC or any card data.
            var emptyFields = HmacFieldOrder
                .Where(f => ReadFieldAsHmacString(transactionObj, f).Length == 0)
                .ToArray();

            var transactionId = ReadFieldAsHmacString(transactionObj, "id");

            _logger.LogWarning(
                "Paymob HMAC verification failed - discarding payload as untrusted. " +
                "TransactionId={TransactionId} EmptySignedFields={EmptySignedFields}",
                long.TryParse(transactionId, out var numericId) ? numericId.ToString() : "n/a",
                string.Join(",", emptyFields));
        }

        return isValid;
    }

    /// <summary>
    /// The webhook must be Paymob -> this API's own endpoint, never a
    /// frontend page - flag a NotificationUrl that clearly isn't.
    /// </summary>
    private void WarnIfNotificationUrlLooksWrong()
    {
        if (string.IsNullOrWhiteSpace(_options.NotificationUrl))
        {
            _logger.LogWarning(
                "[Paymob] Paymob:NotificationUrl is empty - no notification_url is sent with the intention, so the " +
                "webhook depends entirely on the callback URL configured on the integration in Paymob's dashboard.");
            return;
        }

        if (!Uri.TryCreate(_options.NotificationUrl, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.AbsolutePath.EndsWith("/payments/gateway/paymob/webhook", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "[Paymob] Paymob:NotificationUrl should be an absolute https URL ending in " +
                "/payments/gateway/paymob/webhook (this API's webhook endpoint) - check it is not a frontend URL.");
        }
    }

    private void EnsureConfigured(int integrationId, string paymentMethod)
    {
        var missing = new List<string>();

        if (string.IsNullOrWhiteSpace(_options.SecretKey))
        {
            missing.Add("Paymob:SecretKey");
        }

        if (string.IsNullOrWhiteSpace(_options.PublicKey))
        {
            missing.Add("Paymob:PublicKey");
        }

        if (string.IsNullOrWhiteSpace(_options.HmacSecret))
        {
            missing.Add("Paymob:HmacSecret");
        }

        if (integrationId <= 0)
        {
            missing.Add($"integration id for {paymentMethod}");
        }

        if (missing.Count == 0)
        {
            return;
        }

        _logger.LogError(
            "[Paymob] Cannot start a payment - missing configuration: {Missing}. PaymentMethod={PaymentMethod} IntegrationId={IntegrationId}",
            string.Join(", ", missing),
            paymentMethod,
            integrationId);

        throw new InvalidOperationException(
            "بوابة الدفع الإلكتروني غير مُفعّلة على هذا السيرفر - راجع src/Gam3eya.API/SECRETS.md لإعداد مفاتيح Paymob.",
            new Exception($"Missing Paymob configuration: {string.Join(", ", missing)}"));
    }

    /// <summary>
    /// Reads a (possibly dotted, i.e. nested) field's value in exactly the
    /// string form Paymob used when it computed its own HMAC: lowercase
    /// "true"/"false" for booleans, plain digits for numbers, raw text for
    /// strings, and empty string for anything missing (Paymob's own
    /// behavior for absent optional fields like source_data on some
    /// payment methods).
    /// </summary>
    private static string ReadFieldAsHmacString(JsonElement root, string dottedField)
    {
        var current = root;

        foreach (var segment in dottedField.Split('.'))
        {
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(segment, out var next))
            {
                return string.Empty;
            }

            current = next;
        }

        return current.ValueKind switch
        {
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
            JsonValueKind.String => current.GetString() ?? string.Empty,
            JsonValueKind.Number => current.GetRawText(),
            _ => current.GetRawText(),
        };
    }

    private static string ComputeHmacSha512Hex(string data, string secret)
    {
        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Everything worth logging about one intention call - never a key, never billing data.</summary>
    private readonly record struct IntentionCallContext(
        string PaymentMethod,
        int IntegrationId,
        decimal Amount,
        long AmountCents,
        string Currency,
        Guid MerchantOrderId);

    private class PaymobIntentionRequest
    {
        // Paymob's v1 Intention API names this field "amount" - not
        // "amount_cents" like the older Auth Token API - even though the
        // value it expects is still an integer number of cents (e.g.
        // 10000 = 100.00 EGP), same as before. Sending "amount_cents"
        // here gets silently ignored by Paymob and the request is
        // rejected with {"amount":["This field is required."]} since the
        // "amount" key it actually validates was never present.
        public long Amount { get; set; }
        public string Currency { get; set; } = "EGP";
        public int[] PaymentMethods { get; set; } = [];
        public string? SpecialReference { get; set; }
        public string? NotificationUrl { get; set; }
        public string? RedirectionUrl { get; set; }
        public PaymobBillingData BillingData { get; set; } = new();
    }

    private class PaymobBillingData
    {
        public string FirstName { get; set; } = "NA";
        public string LastName { get; set; } = "NA";
        public string? Email { get; set; }
        public string PhoneNumber { get; set; } = "NA";
        public string Apartment { get; set; } = "NA";
        public string Floor { get; set; } = "NA";
        public string Street { get; set; } = "NA";
        public string Building { get; set; } = "NA";
        public string City { get; set; } = "NA";
        public string State { get; set; } = "NA";
        public string Country { get; set; } = "EG";
    }

    private class PaymobIntentionResponse
    {
        [JsonPropertyName("client_secret")]
        public string ClientSecret { get; set; } = string.Empty;
    }
}
