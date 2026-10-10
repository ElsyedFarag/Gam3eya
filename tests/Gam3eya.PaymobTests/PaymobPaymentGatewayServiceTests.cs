using System.Net;
using System.Text.Json;
using FluentAssertions;
using Gam3eya.Infrastructure.PaymentGateway;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Gam3eya.PaymobTests;

public class PaymobPaymentGatewayServiceTests
{
    // The one thing an end user may ever see when Paymob fails.
    private const string UserMessage =
        "تعذر بدء عملية الدفع الإلكتروني حاليًا. برجاء المحاولة لاحقًا أو استخدام وسيلة دفع أخرى.";

    private const string Created = "{\"client_secret\":\"cs_test_123\"}";

    // ---------------------------------------------------------------- request shape

    [Fact]
    public async Task Card_top_up_sends_the_expected_intention_request()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.Created, Created);
        var logger = new ListLogger<PaymobPaymentGatewayService>();
        var service = TestData.CreateService(handler, logger);
        var request = TestData.Request();

        var result = await service.CreateIntentionAsync(request, CancellationToken.None);

        handler.CallCount.Should().Be(1);
        handler.LastMethod.Should().Be(HttpMethod.Post);
        handler.LastPath.Should().Be("/v1/intention/");
        handler.LastAuthScheme.Should().Be("Token");
        handler.LastAuthParameter.Should().Be(TestData.SecretKey);

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        var root = body.RootElement;

        // 100 EGP -> 10000 cents, under the field name "amount" (not "amount_cents") for the Intention API.
        root.GetProperty("amount").GetInt64().Should().Be(10000);
        root.TryGetProperty("amount_cents", out _).Should().BeFalse();
        root.GetProperty("currency").GetString().Should().Be("EGP");
        root.GetProperty("payment_methods").EnumerateArray().Select(e => e.GetInt32())
            .Should().Equal(TestData.CardIntegrationId);
        root.GetProperty("special_reference").GetString().Should().Be(request.MerchantOrderId.ToString());

        result.ClientSecret.Should().Be("cs_test_123");
        result.CheckoutUrl.Should().Contain("/unifiedcheckout/?publicKey=" + Uri.EscapeDataString(TestData.PublicKey));
        result.CheckoutUrl.Should().EndWith("&clientSecret=cs_test_123");
    }

    [Fact]
    public async Task Fractional_amounts_are_rounded_to_whole_cents()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.Created, Created);
        var service = TestData.CreateService(handler, new ListLogger<PaymobPaymentGatewayService>());

        await service.CreateIntentionAsync(TestData.Request(amount: 100.505m), CancellationToken.None);

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        body.RootElement.GetProperty("amount").GetInt64().Should().Be(10051);
    }

    [Theory]
    [InlineData(TestData.CardIntegrationId, "Card")]
    [InlineData(TestData.MobileWalletIntegrationId, "MobileWallet")]
    [InlineData(TestData.KioskIntegrationId, "Fawry")]
    public async Task The_requested_integration_is_the_only_payment_method_offered(int integrationId, string label)
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.Created, Created);
        var service = TestData.CreateService(handler, new ListLogger<PaymobPaymentGatewayService>());

        await service.CreateIntentionAsync(TestData.Request(integrationId, label), CancellationToken.None);

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        body.RootElement.GetProperty("payment_methods").EnumerateArray().Select(e => e.GetInt32())
            .Should().Equal(integrationId)
            .And.NotContain(TestData.CashCollectionIntegrationId);
    }

    [Fact]
    public async Task Without_an_override_the_default_card_integration_is_used()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.Created, Created);
        var logger = new ListLogger<PaymobPaymentGatewayService>();
        var service = TestData.CreateService(handler, logger);

        await service.CreateIntentionAsync(TestData.Request(integrationId: null, label: null), CancellationToken.None);

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        body.RootElement.GetProperty("payment_methods").EnumerateArray().Select(e => e.GetInt32())
            .Should().Equal(TestData.CardIntegrationId);
        logger.AllText.Should().Contain("PaymentMethod=Card");
    }

    // ---------------------------------------------------------------- Paymob 404 / 400 / 401 / 500

    [Fact]
    public async Task Http_404_is_logged_with_full_context_and_never_shown_to_the_user()
    {
        const string paymobBody = "{\"detail\":\"Integration ID/Name does not exist in our system\"}";
        var handler = FakeHttpHandler.Json(HttpStatusCode.NotFound, paymobBody);
        var logger = new ListLogger<PaymobPaymentGatewayService>();
        var service = TestData.CreateService(handler, logger);
        var request = TestData.Request(TestData.MobileWalletIntegrationId, "MobileWallet");

        var act = () => service.CreateIntentionAsync(request, CancellationToken.None);

        var ex = (await act.Should().ThrowAsync<InvalidOperationException>()).Which;

        // What the member sees: the generic Arabic message only.
        ex.Message.Should().Be(UserMessage);
        ex.Message.Should().NotContain("404").And.NotContain("Integration");

        // What a developer sees one click away: status, method, integration id, Paymob's own text.
        ex.InnerException.Should().NotBeNull();
        ex.InnerException!.Message.Should()
            .Contain("404")
            .And.Contain("PaymentMethod=MobileWallet")
            .And.Contain("IntegrationId=" + TestData.MobileWalletIntegrationId)
            .And.Contain("Integration ID/Name does not exist");

        // What the server log says.
        var failure = logger.Entries.Single(e => e.Level == LogLevel.Error && e.Message.Contains("Payment initiation failed"));
        failure.Message.Should()
            .Contain("HttpStatus=404")
            .And.Contain("PaymentMethod=MobileWallet")
            .And.Contain("IntegrationId=" + TestData.MobileWalletIntegrationId)
            .And.Contain("Currency=EGP")
            .And.Contain("Amount=100")
            .And.Contain("AmountCents=10000")
            .And.Contain("MerchantOrderId=" + request.MerchantOrderId)
            .And.Contain("Endpoint=https://accept.paymob.com/v1/intention/")
            .And.Contain("SecretKeyMode=test")
            .And.Contain("SecretKeyFingerprint=" + PaymobConfigurationDiagnostics.Fingerprint(TestData.SecretKey))
            .And.Contain("Integration ID/Name does not exist");

        logger.Entries.Should().Contain(e => e.Level == LogLevel.Error && e.Message.Contains("HTTP 404"));

        // No credential may ever reach the log.
        logger.AllText.Should()
            .NotContain(TestData.SecretKey)
            .And.NotContain(TestData.PublicKey)
            .And.NotContain(TestData.HmacSecret);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task Other_provider_errors_are_user_safe_and_logged(HttpStatusCode status)
    {
        var handler = FakeHttpHandler.Json(status, "{\"detail\":\"provider says no\"}");
        var logger = new ListLogger<PaymobPaymentGatewayService>();
        var service = TestData.CreateService(handler, logger);

        var act = () => service.CreateIntentionAsync(TestData.Request(), CancellationToken.None);

        var ex = (await act.Should().ThrowAsync<InvalidOperationException>()).Which;
        ex.Message.Should().Be(UserMessage);
        ex.InnerException!.Message.Should().Contain(((int)status).ToString()).And.Contain("provider says no");

        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Error && e.Message.Contains("HttpStatus=" + (int)status));
        logger.Entries.Should().NotContain(e => e.Message.Contains("HTTP 404"));
        logger.AllText.Should().NotContain(TestData.SecretKey);
    }

    [Fact]
    public async Task A_very_long_provider_response_is_truncated_in_the_log()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.InternalServerError, new string('x', 50_000));
        var logger = new ListLogger<PaymobPaymentGatewayService>();
        var service = TestData.CreateService(handler, logger);

        var act = () => service.CreateIntentionAsync(TestData.Request(), CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>();

        logger.AllText.Length.Should().BeLessThan(10_000);
        logger.AllText.Should().Contain("(truncated)");
    }

    // ---------------------------------------------------------------- timeout / network

    [Fact]
    public async Task A_timeout_is_a_user_safe_failure_and_is_logged()
    {
        var handler = new FakeHttpHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var logger = new ListLogger<PaymobPaymentGatewayService>();
        var service = TestData.CreateService(handler, logger, timeout: TimeSpan.FromMilliseconds(50));

        var act = () => service.CreateIntentionAsync(TestData.Request(), CancellationToken.None);

        var ex = (await act.Should().ThrowAsync<InvalidOperationException>()).Which;
        ex.Message.Should().Be(UserMessage);
        ex.InnerException.Should().BeOfType<TimeoutException>();
        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Error
            && e.Message.Contains("timed out")
            && e.Message.Contains("IntegrationId=" + TestData.CardIntegrationId));
    }

    [Fact]
    public async Task A_network_failure_is_a_user_safe_failure_and_is_logged()
    {
        var handler = new FakeHttpHandler((_, _) => throw new HttpRequestException("connection refused"));
        var logger = new ListLogger<PaymobPaymentGatewayService>();
        var service = TestData.CreateService(handler, logger);

        var act = () => service.CreateIntentionAsync(TestData.Request(), CancellationToken.None);

        var ex = (await act.Should().ThrowAsync<InvalidOperationException>()).Which;
        ex.Message.Should().Be(UserMessage);
        ex.InnerException.Should().BeOfType<HttpRequestException>();
        logger.Entries.Should().Contain(e => e.Level == LogLevel.Error && e.Message.Contains("could not reach Paymob"));
    }

    [Fact]
    public async Task Cancellation_requested_by_the_caller_is_not_reported_as_a_gateway_failure()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.Created, Created);
        var service = TestData.CreateService(handler, new ListLogger<PaymobPaymentGatewayService>());
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => service.CreateIntentionAsync(TestData.Request(), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    // ---------------------------------------------------------------- configuration / validation

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task A_missing_or_invalid_integration_id_is_rejected_without_calling_paymob(int integrationId)
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.Created, Created);
        var logger = new ListLogger<PaymobPaymentGatewayService>();
        var options = TestData.ValidOptions();
        options.IntegrationId = 0;
        var service = TestData.CreateService(handler, logger, options);

        var act = () => service.CreateIntentionAsync(TestData.Request(integrationId, "MobileWallet"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        handler.CallCount.Should().Be(0);
        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Error
            && e.Message.Contains("missing configuration")
            && e.Message.Contains("PaymentMethod=MobileWallet"));
    }

    [Fact]
    public async Task No_override_and_no_default_integration_id_is_rejected_without_calling_paymob()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.Created, Created);
        var options = TestData.ValidOptions();
        options.IntegrationId = 0;
        var service = TestData.CreateService(handler, new ListLogger<PaymobPaymentGatewayService>(), options);

        var act = () => service.CreateIntentionAsync(TestData.Request(integrationId: null, label: null), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        handler.CallCount.Should().Be(0);
    }

    [Theory]
    [InlineData("SecretKey")]
    [InlineData("PublicKey")]
    [InlineData("HmacSecret")]
    public async Task Missing_credentials_are_rejected_without_calling_paymob(string missing)
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.Created, Created);
        var logger = new ListLogger<PaymobPaymentGatewayService>();
        var options = TestData.ValidOptions();

        switch (missing)
        {
            case "SecretKey": options.SecretKey = string.Empty; break;
            case "PublicKey": options.PublicKey = string.Empty; break;
            case "HmacSecret": options.HmacSecret = string.Empty; break;
        }

        var service = TestData.CreateService(handler, logger, options);

        var act = () => service.CreateIntentionAsync(TestData.Request(), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        handler.CallCount.Should().Be(0);
        logger.AllText.Should().Contain("Paymob:" + missing);
    }

    [Fact]
    public async Task Non_positive_amounts_are_rejected_without_calling_paymob()
    {
        foreach (var amount in new[] { 0m, -5m, 0.004m })
        {
            var handler = FakeHttpHandler.Json(HttpStatusCode.Created, Created);
            var service = TestData.CreateService(handler, new ListLogger<PaymobPaymentGatewayService>());

            var act = () => service.CreateIntentionAsync(TestData.Request(amount: amount), CancellationToken.None);

            await act.Should().ThrowAsync<ArgumentException>();
            handler.CallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task A_public_key_that_is_really_the_legacy_api_key_is_called_out_in_the_log()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.Created, Created);
        var logger = new ListLogger<PaymobPaymentGatewayService>();
        var options = TestData.ValidOptions();
        options.PublicKey = TestData.ApiKey;
        var service = TestData.CreateService(handler, logger, options);

        await service.CreateIntentionAsync(TestData.Request(), CancellationToken.None);

        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Warning && e.Message.Contains("Paymob:PublicKey does not look like a Paymob public key"));
        logger.AllText.Should().NotContain(TestData.ApiKey);
    }

    [Fact]
    public async Task Successful_calls_never_log_the_client_secret_or_any_key()
    {
        var handler = FakeHttpHandler.Json(HttpStatusCode.Created, Created);
        var logger = new ListLogger<PaymobPaymentGatewayService>();
        var service = TestData.CreateService(handler, logger);

        await service.CreateIntentionAsync(TestData.Request(), CancellationToken.None);

        logger.AllText.Should()
            .Contain("Intention created")
            .And.NotContain("cs_test_123")
            .And.NotContain(TestData.SecretKey)
            .And.NotContain(TestData.PublicKey)
            .And.NotContain(TestData.HmacSecret);
    }
}
