using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Gam3eya.Infrastructure.PaymentGateway;
using System.Net;
using Xunit;

namespace Gam3eya.PaymobTests;

/// <summary>
/// HMAC verification of Paymob's "transaction processed" callback. The expected signature is built
/// here independently, straight from Paymob's documented field order, so these tests fail if the
/// service's field order or algorithm ever drifts.
/// </summary>
public class WebhookSignatureTests
{
    private static PaymobPaymentGatewayService Service(string? hmacSecret = null)
    {
        var options = TestData.ValidOptions();
        options.HmacSecret = hmacSecret ?? TestData.HmacSecret;
        return TestData.CreateService(
            FakeHttpHandler.Json(HttpStatusCode.OK, "{}"),
            new ListLogger<PaymobPaymentGatewayService>(),
            options);
    }

    private static string Hmac(string secret, string data)
    {
        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(data))).ToLowerInvariant();
    }

    /// <summary>A successful card payment; the signature is over Paymob's 20 documented fields, in order.</summary>
    private static (JsonElement Obj, string Hmac) CardPayment(long amountCents = 10000)
    {
        var json =
            "{\"id\":123456,\"pending\":false,\"amount_cents\":" + amountCents + ",\"success\":true," +
            "\"is_auth\":false,\"is_capture\":false,\"is_standalone_payment\":true,\"is_voided\":false," +
            "\"is_refunded\":false,\"is_3d_secure\":true,\"integration_id\":5769181,\"has_parent_transaction\":false," +
            "\"order\":{\"id\":789,\"merchant_order_id\":\"" + Guid.NewGuid() + "\"}," +
            "\"created_at\":\"2026-09-20T10:00:00.000000\",\"currency\":\"EGP\",\"error_occured\":false,\"owner\":1193187," +
            "\"source_data\":{\"pan\":\"2346\",\"sub_type\":\"MasterCard\",\"type\":\"card\"}}";

        var signed = string.Concat(
            amountCents, "2026-09-20T10:00:00.000000", "EGP", "false", "false", "123456", "5769181",
            "true", "false", "false", "false", "true", "false", "789", "1193187", "false",
            "2346", "MasterCard", "card", "true");

        return (JsonDocument.Parse(json).RootElement.Clone(), Hmac(TestData.HmacSecret, signed));
    }

    [Fact]
    public void A_correctly_signed_callback_is_accepted()
    {
        var (obj, hmac) = CardPayment();

        Service().VerifyWebhookSignature(obj, hmac).Should().BeTrue();
    }

    [Fact]
    public void The_signature_comparison_is_case_insensitive_and_ignores_surrounding_whitespace()
    {
        var (obj, hmac) = CardPayment();

        Service().VerifyWebhookSignature(obj, "  " + hmac.ToUpperInvariant() + " ").Should().BeTrue();
    }

    [Fact]
    public void A_payload_whose_amount_was_changed_after_signing_is_rejected()
    {
        var (_, hmacForTenThousand) = CardPayment(10000);
        var (forged, _) = CardPayment(100);

        Service().VerifyWebhookSignature(forged, hmacForTenThousand).Should().BeFalse();
    }

    [Fact]
    public void A_callback_signed_with_a_different_secret_is_rejected()
    {
        var (obj, hmac) = CardPayment();

        Service("SOME-OTHER-SECRET").VerifyWebhookSignature(obj, hmac).Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-real-signature")]
    public void A_missing_or_garbage_signature_is_rejected(string received)
    {
        var (obj, _) = CardPayment();

        Service().VerifyWebhookSignature(obj, received).Should().BeFalse();
    }

    [Fact]
    public void When_the_hmac_secret_is_not_configured_nothing_is_ever_accepted()
    {
        var (obj, hmac) = CardPayment();

        Service(hmacSecret: string.Empty).VerifyWebhookSignature(obj, hmac).Should().BeFalse();
    }

    [Fact]
    public void Absent_optional_fields_count_as_empty_strings_like_Paymob_does()
    {
        // e.g. a wallet payment with no source_data object at all.
        var json =
            "{\"id\":55,\"pending\":false,\"amount_cents\":5000,\"success\":true,\"is_auth\":false,\"is_capture\":false," +
            "\"is_standalone_payment\":true,\"is_voided\":false,\"is_refunded\":false,\"is_3d_secure\":false," +
            "\"integration_id\":5814467,\"has_parent_transaction\":false,\"order\":{\"id\":12}," +
            "\"created_at\":\"2026-09-20T11:00:00.000000\",\"currency\":\"EGP\",\"error_occured\":false,\"owner\":1193187}";

        var signed = string.Concat(
            "5000", "2026-09-20T11:00:00.000000", "EGP", "false", "false", "55", "5814467",
            "false", "false", "false", "false", "true", "false", "12", "1193187", "false",
            "", "", "", "true");

        var obj = JsonDocument.Parse(json).RootElement.Clone();

        Service().VerifyWebhookSignature(obj, Hmac(TestData.HmacSecret, signed)).Should().BeTrue();
    }

    [Fact]
    public void Rejected_signatures_never_put_the_received_hmac_or_the_secret_in_the_log()
    {
        var logger = new ListLogger<PaymobPaymentGatewayService>();
        var service = TestData.CreateService(FakeHttpHandler.Json(HttpStatusCode.OK, "{}"), logger);
        var (obj, _) = CardPayment();
        const string received = "deadbeefdeadbeefdeadbeefdeadbeef";

        service.VerifyWebhookSignature(obj, received).Should().BeFalse();

        logger.AllText.Should().NotContain(received).And.NotContain(TestData.HmacSecret);
    }
}
