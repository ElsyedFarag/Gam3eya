using System.Text.RegularExpressions;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Common;
using Gam3eya.Contracts.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Infrastructure.PaymentGateway;

/// <summary>
/// Paymob's direct Accept API - the same four calls every Paymob SDK makes:
///   POST /api/auth/tokens             { api_key }                          -> token
///   POST /api/ecommerce/orders        { auth_token, amount_cents, merchant_order_id, ... } -> id
///   POST /api/acceptance/payment_keys { auth_token, order_id, integration_id, billing_data, ... } -> token
///   POST /api/acceptance/payments/pay { source, payment_token }
///     wallet: source = { identifier: "01xxxxxxxxx", subtype: "WALLET" }   -> redirect_url / success
///     kiosk : source = { identifier: "AGGREGATOR",  subtype: "AGGREGATOR" } -> data.bill_reference
///
/// merchant_order_id is what later comes back on the webhook as order.merchant_order_id, so the
/// existing HandlePaymobWebhookCommand credits these payments exactly like a card payment.
///
/// Never logged: the API key, auth token, payment key, the wallet phone number and response bodies
/// of successful calls. A failed step logs Paymob's (truncated, digit-masked) error text and also
/// carries it on InnerException.
/// </summary>
public class PaymobDirectPaymentService : IPaymobDirectPaymentService
{
    private readonly HttpClient _httpClient;
    private readonly PaymobOptions _options;
    private readonly ILogger<PaymobDirectPaymentService> _logger;

    public PaymobDirectPaymentService(
        HttpClient httpClient,
        IOptions<PaymobOptions> options,
        ILogger<PaymobDirectPaymentService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<DirectWalletPaymentResult> PayWithWalletAsync(
        DirectPaymentRequest request,
        string walletPhoneNumber,
        CancellationToken cancellationToken)
    {
        var (paymentKey, orderId) = await PreparePaymentKeyAsync(request, cancellationToken);

        var body = new JsonObject
        {
            ["source"] = new JsonObject { ["identifier"] = walletPhoneNumber, ["subtype"] = "WALLET" },
            ["payment_token"] = paymentKey,
        };

        using var json = await PostAsync(
            "/api/acceptance/payments/pay", body, "wallet payment",
            request.IntegrationId, orderId, cancellationToken);
        var root = json.RootElement;

        var redirectUrl = ReadString(root, "redirect_url");
        var success = ReadBool(root, "success");

        if (string.IsNullOrWhiteSpace(redirectUrl) && !success && !ReadBool(root, "pending"))
        {
            // Paymob answered 200 but the wallet payment was refused (e.g. the number has no wallet).
            var providerMessage = ReadNested(root, "data", "message");

            throw new InvalidOperationException(
                TranslateWalletFailureMessage(providerMessage),
                new Exception($"Paymob wallet pay was not accepted. message={providerMessage}"));
        }

        _logger.LogInformation(
            "[Paymob] Wallet payment started MerchantOrderId={MerchantOrderId} IntegrationId={IntegrationId} OrderId={OrderId} HasRedirect={HasRedirect}",
            request.MerchantOrderId, request.IntegrationId, orderId, !string.IsNullOrWhiteSpace(redirectUrl));

        return new DirectWalletPaymentResult(
            string.IsNullOrWhiteSpace(redirectUrl) ? null : redirectUrl,
            ReadScalar(root, "id"));
    }

    public async Task<DirectKioskPaymentResult> CreateKioskReferenceAsync(
        DirectPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var (paymentKey, orderId) = await PreparePaymentKeyAsync(request, cancellationToken);

        var body = new JsonObject
        {
            ["source"] = new JsonObject { ["identifier"] = "AGGREGATOR", ["subtype"] = "AGGREGATOR" },
            ["payment_token"] = paymentKey,
        };

        using var json = await PostAsync(
            "/api/acceptance/payments/pay", body, "kiosk reference",
            request.IntegrationId, orderId, cancellationToken);
        var root = json.RootElement;

        var reference = ReadNested(root, "data", "bill_reference") ?? ReadScalar(root, "bill_reference");

        if (string.IsNullOrWhiteSpace(reference))
        {
            throw new InvalidOperationException(
                "تعذر إنشاء كود الدفع من فوري حاليًا. حاول تاني بعد شوية.",
                new Exception("Paymob kiosk response carried no data.bill_reference."));
        }

        _logger.LogInformation(
            "[Paymob] Kiosk reference created MerchantOrderId={MerchantOrderId} IntegrationId={IntegrationId} OrderId={OrderId}",
            request.MerchantOrderId, request.IntegrationId, orderId);

        return new DirectKioskPaymentResult(reference.Trim());
    }

    // ---- shared preparation: auth -> order -> payment key ----

    private async Task<(string PaymentKey, string OrderId)> PreparePaymentKeyAsync(DirectPaymentRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey) || request.IntegrationId <= 0)
        {
            throw new InvalidOperationException(
                "وسيلة الدفع دي غير مفعّلة على السيرفر حاليًا.",
                new Exception("Paymob:ApiKey or the integration id is not configured."));
        }

        var amountCents = MoneyConversion.ToPaymobAmountCents(request.Amount);

        using var auth = await PostAsync(
            "/api/auth/tokens", new JsonObject { ["api_key"] = _options.ApiKey }, "authentication",
            request.IntegrationId, orderId: null, cancellationToken);
        var authToken = ReadString(auth.RootElement, "token")
            ?? throw new InvalidOperationException("استجابة غير متوقعة من بوابة الدفع.", new Exception("Paymob auth returned no token."));

        using var order = await PostAsync(
            "/api/ecommerce/orders",
            new JsonObject
            {
                ["auth_token"] = authToken,
                ["delivery_needed"] = false,
                ["amount_cents"] = amountCents,
                ["currency"] = _options.Currency,
                ["merchant_order_id"] = request.MerchantOrderId.ToString(),
                ["items"] = new JsonArray(),
            },
            "order registration",
            request.IntegrationId, orderId: null, cancellationToken);
        var orderId = ReadScalar(order.RootElement, "id")
            ?? throw new InvalidOperationException("استجابة غير متوقعة من بوابة الدفع.", new Exception("Paymob order returned no id."));

        using var key = await PostAsync(
            "/api/acceptance/payment_keys",
            new JsonObject
            {
                ["auth_token"] = authToken,
                ["amount_cents"] = amountCents.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["expiration"] = 3600,
                ["order_id"] = long.TryParse(orderId, out var numericOrderId) ? numericOrderId : orderId,
                ["currency"] = _options.Currency,
                ["integration_id"] = request.IntegrationId,
                ["billing_data"] = new JsonObject
                {
                    ["first_name"] = request.CustomerFirstName,
                    ["last_name"] = request.CustomerLastName,
                    ["email"] = request.CustomerEmail,
                    ["phone_number"] = string.IsNullOrWhiteSpace(request.CustomerPhone) ? "NA" : request.CustomerPhone,
                    ["apartment"] = "NA",
                    ["floor"] = "NA",
                    ["street"] = "NA",
                    ["building"] = "NA",
                    ["shipping_method"] = "NA",
                    ["postal_code"] = "NA",
                    ["city"] = "NA",
                    ["country"] = "EG",
                    ["state"] = "NA",
                },
            },
            "payment key",
            request.IntegrationId, orderId, cancellationToken);

        return (ReadString(key.RootElement, "token")
            ?? throw new InvalidOperationException("استجابة غير متوقعة من بوابة الدفع.", new Exception("Paymob payment key returned no token.")),
            orderId);
    }

    /// <summary>
    /// Maps Paymob's own English <c>data.message</c> text on a refused
    /// mobile-wallet payment to a clear Arabic message a member can act on,
    /// instead of the previous one-size-fits-all "couldn't start" message.
    /// Falls back to that generic message for anything not recognized
    /// below - Paymob's exact wording for a given failure reason isn't
    /// part of any documented, stable contract, so this only ever narrows
    /// an already-safe default rather than replacing it with something
    /// that could be wrong.
    ///
    /// "Receiver is not registered" is Paymob's own sandbox behavior for
    /// any wallet number other than the documented test number
    /// (01010101010 - see README.md's Paymob sandbox section) - it is
    /// expected, not a bug, whenever a real-looking number is used against
    /// a test/sandbox integration.
    /// </summary>
    private static string TranslateWalletFailureMessage(string? providerMessage)
    {
        if (string.IsNullOrWhiteSpace(providerMessage))
        {
            return DefaultWalletFailureMessage;
        }

        if (providerMessage.Contains("Receiver is not registered", StringComparison.OrdinalIgnoreCase))
        {
            return "الرقم المُدخل غير مسجَّل على محفظة موبايل. تأكد من الرقم وحاول مرة أخرى " +
                   "(في وضع الاختبار/Sandbox، استخدم الرقم التجريبي الموثّق في README.md).";
        }

        if (providerMessage.Contains("insufficient", StringComparison.OrdinalIgnoreCase)
            || providerMessage.Contains("balance", StringComparison.OrdinalIgnoreCase))
        {
            return "رصيد المحفظة غير كافٍ لإتمام هذه العملية.";
        }

        if (providerMessage.Contains("declined", StringComparison.OrdinalIgnoreCase)
            || providerMessage.Contains("rejected", StringComparison.OrdinalIgnoreCase))
        {
            return "تم رفض عملية الدفع من مزوّد المحفظة. برجاء المحاولة مرة أخرى أو استخدام وسيلة دفع أخرى.";
        }

        if (providerMessage.Contains("timeout", StringComparison.OrdinalIgnoreCase)
            || providerMessage.Contains("expired", StringComparison.OrdinalIgnoreCase))
        {
            return "انتهت مهلة عملية الدفع بالمحفظة. برجاء المحاولة مرة أخرى.";
        }

        return DefaultWalletFailureMessage;
    }

    private const string DefaultWalletFailureMessage =
        "تعذر بدء الدفع بالمحفظة. اتأكد إن الرقم مسجّل على محفظة موبايل وحاول تاني.";

    private static string SafeForLog(string body)
    {
        var masked = Regex.Replace(body, @"\d{10,}", "***");
        return masked.Length <= 500 ? masked : masked[..500] + "...(truncated)";
    }

    private async Task<JsonDocument> PostAsync(
        string path,
        JsonNode body,
        string stage,
        int? integrationId,
        string? orderId,
        CancellationToken cancellationToken)
    {
        using var response = await _httpClient.PostAsJsonAsync(path, body, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);

            // Paymob's own refusal text is what explains a 400/404, so it is logged - truncated, and with any
            // run of 10+ digits (a phone number) masked in case the provider echoes request data back.
            // IntegrationId and OrderId are included (both are non-sensitive Paymob-side identifiers, not
            // secrets) so a failed request can actually be matched back to a specific integration/order when
            // investigating a report like "Kiosk returns 400" - the stage name alone wasn't enough to tell
            // which integration or order was involved.
            _logger.LogError(
                "Paymob direct API step '{Stage}' failed with status {StatusCode}. IntegrationId={IntegrationId} OrderId={OrderId} PaymobResponse={PaymobResponse}",
                stage,
                (int)response.StatusCode,
                integrationId,
                orderId,
                SafeForLog(errorBody));

            throw new InvalidOperationException(
                "تعذر إتمام الطلب مع بوابة الدفع حاليًا. برجاء المحاولة لاحقًا أو استخدام وسيلة دفع أخرى.",
                new Exception($"Paymob {(int)response.StatusCode} at '{stage}' (IntegrationId={integrationId}, OrderId={orderId}): {errorBody}"));
        }

        var text = await response.Content.ReadAsStringAsync(cancellationToken);

        try
        {
            return JsonDocument.Parse(text);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("استجابة غير متوقعة من بوابة الدفع.", ex);
        }
    }

    // Paymob is loose about types (numbers vs strings, "true" vs true) - read defensively.
    private static string? ReadString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string? ReadScalar(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };
    }

    private static string? ReadNested(JsonElement element, string parent, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(parent, out var inner)
            ? ReadScalar(inner, name)
            : null;

    private static bool ReadBool(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
        {
            return false;
        }

        return value.ValueKind == JsonValueKind.True
            || (value.ValueKind == JsonValueKind.String && bool.TryParse(value.GetString(), out var parsed) && parsed);
    }
}