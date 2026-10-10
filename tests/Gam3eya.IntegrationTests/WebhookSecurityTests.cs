using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// Confirms PaymobPaymentGatewayService.VerifyWebhookSignature is actually
/// wired up end-to-end through the real HTTP endpoint: a callback with a
/// missing or wrong HMAC must be rejected (401), never processed.
///
/// Deliberately scoped to just the signature check, not a full
/// valid-signature "does it credit the wallet exactly once" test - that
/// needs a WalletTopUpTransaction row whose MerchantOrderId/amount/
/// currency/integration id all line up exactly with what the webhook
/// claims, which is worth its own carefully-verified test (see
/// FINAL_REPORT's test-coverage notes) rather than guessing that shape
/// here without being able to run this project in this environment.
/// </summary>
public class WebhookSecurityTests : IClassFixture<CustomWebApplicationFactory>
{
    // Must match CustomWebApplicationFactory's Paymob:HmacSecret exactly.
    private const string ConfiguredHmacSecret = "integration-tests-hmac-secret";

    // Same field order/formatting as PaymobPaymentGatewayService.HmacFieldOrder
    // and ReadFieldAsHmacString - a minimal but complete transaction object
    // covering every signed field, values chosen only to be well-formed,
    // not to correspond to any real transaction.
    private static readonly object TransactionObj = new
    {
        amount_cents = 10000,
        created_at = "2026-01-01T00:00:00Z",
        currency = "EGP",
        error_occured = false,
        has_parent_transaction = false,
        id = 123456789,
        integration_id = 1,
        is_3d_secure = false,
        is_auth = false,
        is_capture = false,
        is_refunded = false,
        is_standalone_payment = true,
        is_voided = false,
        order = new { id = 987654321 },
        owner = 555,
        pending = false,
        source_data = new { pan = "1234", sub_type = "Visa", type = "card" },
        success = true,
        merchant_order_id = Guid.NewGuid().ToString(),
    };

    private readonly CustomWebApplicationFactory _factory;

    public WebhookSecurityTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private static string ComputeValidHmac()
    {
        string[] fieldOrder =
        [
            "amount_cents", "created_at", "currency", "error_occured", "has_parent_transaction",
            "id", "integration_id", "is_3d_secure", "is_auth", "is_capture", "is_refunded",
            "is_standalone_payment", "is_voided", "order.id", "owner", "pending",
            "source_data.pan", "source_data.sub_type", "source_data.type", "success",
        ];

        var json = System.Text.Json.JsonSerializer.SerializeToElement(TransactionObj);
        var concatenated = new StringBuilder();

        foreach (var field in fieldOrder)
        {
            var current = json;
            foreach (var segment in field.Split('.'))
            {
                current = current.TryGetProperty(segment, out var next) ? next : default;
            }

            concatenated.Append(current.ValueKind switch
            {
                System.Text.Json.JsonValueKind.True => "true",
                System.Text.Json.JsonValueKind.False => "false",
                System.Text.Json.JsonValueKind.String => current.GetString(),
                System.Text.Json.JsonValueKind.Number => current.GetRawText(),
                _ => string.Empty,
            });
        }

        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(ConfiguredHmacSecret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(concatenated.ToString()))).ToLowerInvariant();
    }

    [Fact]
    public async Task A_webhook_with_no_hmac_query_parameter_is_rejected()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/payments/gateway/paymob/webhook",
            new { obj = TransactionObj });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_webhook_with_a_forged_hmac_is_rejected()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/payments/gateway/paymob/webhook?hmac=not-the-real-signature-obviously",
            new { obj = TransactionObj });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_webhook_with_a_correctly_computed_hmac_passes_signature_verification()
    {
        // This only proves the signature check itself accepts a
        // correctly-computed HMAC (i.e. the check isn't simply "always
        // reject") - it does NOT assert a 200, because this
        // merchant_order_id/integration_id combination matches no real
        // transaction row, and what the handler does next for an unknown
        // order is intentionally out of scope here (see this class's doc
        // comment). It must specifically NOT be 401 (which would mean
        // verification itself rejected a valid signature).
        using var client = _factory.CreateTestClient();

        var validHmac = ComputeValidHmac();

        var response = await client.PostAsJsonAsync(
            $"/api/v1/payments/gateway/paymob/webhook?hmac={validHmac}",
            new { obj = TransactionObj });

        response.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized);
    }
}
