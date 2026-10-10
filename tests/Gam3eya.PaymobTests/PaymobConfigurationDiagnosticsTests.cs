using FluentAssertions;
using Gam3eya.Infrastructure.PaymentGateway;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Gam3eya.PaymobTests;

public class PaymobConfigurationDiagnosticsTests
{
    [Theory]
    [InlineData("egy_sk_test_abc", "test")]
    [InlineData("egy_pk_live_abc", "live")]
    [InlineData("something-else", "unrecognized")]
    [InlineData("", "missing")]
    [InlineData(null, "missing")]
    public void Key_mode_comes_from_the_prefix_only(string? key, string expected)
    {
        PaymobConfigurationDiagnostics.KeyMode(key).Should().Be(expected);
    }

    [Fact]
    public void The_legacy_api_key_is_not_mistaken_for_a_public_key()
    {
        PaymobConfigurationDiagnostics.LooksLikePublicKey(TestData.PublicKey).Should().BeTrue();
        PaymobConfigurationDiagnostics.LooksLikePublicKey(TestData.ApiKey).Should().BeFalse();
        PaymobConfigurationDiagnostics.LooksLikeSecretKey(TestData.SecretKey).Should().BeTrue();
        PaymobConfigurationDiagnostics.LooksLikeSecretKey(TestData.PublicKey).Should().BeFalse();
    }

    [Fact]
    public void The_fingerprint_is_short_stable_and_reveals_nothing_of_the_key()
    {
        var fingerprint = PaymobConfigurationDiagnostics.Fingerprint(TestData.SecretKey);

        fingerprint.Should().HaveLength(8).And.MatchRegex("^[0-9a-f]{8}$");
        PaymobConfigurationDiagnostics.Fingerprint(TestData.SecretKey).Should().Be(fingerprint);
        PaymobConfigurationDiagnostics.Fingerprint(TestData.SecretKey + "x").Should().NotBe(fingerprint);
        PaymobConfigurationDiagnostics.Fingerprint(string.Empty).Should().Be("none");
        TestData.SecretKey.Should().NotContain(fingerprint);
    }

    [Fact]
    public void A_correct_configuration_has_no_problems()
    {
        PaymobConfigurationDiagnostics.FindProblems(TestData.ValidOptions()).Should().BeEmpty();
    }

    [Fact]
    public void A_public_key_that_is_the_legacy_api_key_is_reported()
    {
        var options = TestData.ValidOptions();
        options.PublicKey = TestData.ApiKey;

        PaymobConfigurationDiagnostics.FindProblems(options).Should()
            .ContainSingle(p => p.Contains("Paymob:PublicKey") && p.Contains("legacy API Key"));
    }

    [Fact]
    public void Mixing_test_and_live_keys_is_reported()
    {
        var options = TestData.ValidOptions();
        options.PublicKey = "egy_pk_live_" + new string('c', 64);

        PaymobConfigurationDiagnostics.FindProblems(options).Should().Contain(p => p.Contains("mixing modes"));
    }

    [Fact]
    public void Two_methods_pointing_at_the_same_integration_are_reported()
    {
        var options = TestData.ValidOptions();
        options.KioskIntegrationId = options.IntegrationId;

        PaymobConfigurationDiagnostics.FindProblems(options).Should()
            .Contain(p => p.Contains("more than one payment method") && p.Contains(TestData.CardIntegrationId.ToString()));
    }

    [Fact]
    public void A_non_EGP_currency_is_reported()
    {
        var options = TestData.ValidOptions();
        options.Currency = "USD";

        PaymobConfigurationDiagnostics.FindProblems(options).Should().Contain(p => p.Contains("USD"));
    }

    [Fact]
    public void A_missing_hmac_secret_and_card_integration_are_reported()
    {
        var options = TestData.ValidOptions();
        options.HmacSecret = string.Empty;
        options.IntegrationId = 0;

        var problems = PaymobConfigurationDiagnostics.FindProblems(options);

        problems.Should().Contain(p => p.Contains("Paymob:HmacSecret"));
        problems.Should().Contain(p => p.Contains("Paymob:IntegrationId"));
    }

    [Fact]
    public void A_missing_wallet_integration_id_is_reported()
    {
        var options = TestData.ValidOptions();
        options.WalletIntegrationId = 0;

        PaymobConfigurationDiagnostics.FindProblems(options).Should()
            .Contain(p => p.Contains("Paymob:WalletIntegrationId"));
    }

    [Fact]
    public void A_missing_kiosk_integration_id_is_reported()
    {
        var options = TestData.ValidOptions();
        options.KioskIntegrationId = 0;

        PaymobConfigurationDiagnostics.FindProblems(options).Should()
            .Contain(p => p.Contains("Paymob:KioskIntegrationId"));
    }

    [Fact]
    public void A_missing_instapay_integration_id_is_not_reported_as_a_problem()
    {
        // Unlike Wallet/Kiosk, InstaPay is expected to be 0 until Paymob enables it on this
        // account (see PaymobConfigurationDiagnostics' class doc comment) - it gets an
        // informational startup log line instead, not a "problem" warning.
        var options = TestData.ValidOptions();
        options.InstapayIntegrationId = 0;

        PaymobConfigurationDiagnostics.FindProblems(options).Should()
            .NotContain(p => p.Contains("Paymob:InstapayIntegrationId"));
    }

    [Fact]
    public void The_startup_log_shows_the_integration_mapping_and_no_credential()
    {
        var logger = new ListLogger<PaymobConfigurationDiagnosticsTests>();
        var options = TestData.ValidOptions();
        options.ApiKey = TestData.ApiKey;

        PaymobConfigurationDiagnostics.LogEffectiveConfiguration(options, logger);

        logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Information);
        logger.AllText.Should()
            .Contain("CardIntegrationId=" + TestData.CardIntegrationId)
            .And.Contain("MobileWalletIntegrationId=" + TestData.MobileWalletIntegrationId)
            .And.Contain("KioskIntegrationId=" + TestData.KioskIntegrationId)
            .And.Contain("SecretKeyMode=test")
            .And.Contain("HasApiKey=True")
            .And.Contain("SecretKeyFingerprint=" + PaymobConfigurationDiagnostics.Fingerprint(TestData.SecretKey))
            .And.NotContain(TestData.SecretKey)
            .And.NotContain(TestData.PublicKey)
            .And.NotContain(TestData.HmacSecret)
            .And.NotContain(TestData.ApiKey)
            .And.NotContain(TestData.CashCollectionIntegrationId.ToString());
    }

    [Fact]
    public void Problems_found_at_startup_are_logged_as_warnings()
    {
        var logger = new ListLogger<PaymobConfigurationDiagnosticsTests>();
        var options = TestData.ValidOptions();
        options.PublicKey = TestData.ApiKey;

        PaymobConfigurationDiagnostics.LogEffectiveConfiguration(options, logger);

        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Warning && e.Message.Contains("Paymob:PublicKey"));
    }
}
