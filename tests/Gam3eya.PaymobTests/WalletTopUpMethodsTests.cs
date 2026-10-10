using FluentAssertions;
using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Contracts.Options;
using Gam3eya.Domain.Enums;
using Xunit;

namespace Gam3eya.PaymobTests;

/// <summary>The single mapping: member-facing method -> Paymob integration id (WalletTopUpMethods).</summary>
public class WalletTopUpMethodsTests
{
    private static readonly InstaPaySettings NoInstaPay = new();

    [Theory]
    [InlineData(WalletTopUpMethod.Card, TestData.CardIntegrationId)]
    [InlineData(WalletTopUpMethod.MobileWallet, TestData.MobileWalletIntegrationId)]
    [InlineData(WalletTopUpMethod.Fawry, TestData.KioskIntegrationId)]
    public void Each_method_resolves_to_its_own_integration(WalletTopUpMethod method, int expected)
    {
        WalletTopUpMethods.ResolveIntegrationId(TestData.ValidOptions(), method).Should().Be(expected);
    }

    [Fact]
    public void No_method_ever_resolves_to_the_Cash_Collection_integration()
    {
        var options = TestData.ValidOptions();

        foreach (var method in Enum.GetValues<WalletTopUpMethod>())
        {
            WalletTopUpMethods.ResolveIntegrationId(options, method).Should().NotBe(TestData.CashCollectionIntegrationId);
        }
    }

    [Fact]
    public void Two_methods_never_share_an_integration_id_with_the_expected_configuration()
    {
        var options = TestData.ValidOptions();

        var ids = Enum.GetValues<WalletTopUpMethod>()
            .Select(m => WalletTopUpMethods.ResolveIntegrationId(options, m))
            .Where(id => id is not null)
            .ToList();

        ids.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void An_integration_left_at_zero_hides_the_method_instead_of_sending_a_bad_id_to_Paymob()
    {
        var options = TestData.ValidOptions();
        options.WalletIntegrationId = 0;

        WalletTopUpMethods.ResolveIntegrationId(options, WalletTopUpMethod.MobileWallet).Should().BeNull();
        WalletTopUpMethods.ResolveFlow(options, NoInstaPay, WalletTopUpMethod.MobileWallet).Should().BeNull();
        WalletTopUpMethods.Available(options, NoInstaPay).Should().NotContain(WalletTopUpMethod.MobileWallet);
    }

    [Fact]
    public void Without_an_api_key_every_method_uses_the_hosted_checkout()
    {
        var options = TestData.ValidOptions();
        options.ApiKey = string.Empty;

        WalletTopUpMethods.ResolveFlow(options, NoInstaPay, WalletTopUpMethod.Card).Should().Be(WalletTopUpFlow.PaymobCheckout);
        WalletTopUpMethods.ResolveFlow(options, NoInstaPay, WalletTopUpMethod.MobileWallet).Should().Be(WalletTopUpFlow.PaymobCheckout);
        WalletTopUpMethods.ResolveFlow(options, NoInstaPay, WalletTopUpMethod.Fawry).Should().Be(WalletTopUpFlow.PaymobCheckout);
    }

    [Fact]
    public void With_an_api_key_the_wallet_and_Fawry_switch_to_their_in_app_flows()
    {
        var options = TestData.ValidOptions();
        options.ApiKey = TestData.ApiKey;

        WalletTopUpMethods.ResolveFlow(options, NoInstaPay, WalletTopUpMethod.Card).Should().Be(WalletTopUpFlow.PaymobCheckout);
        WalletTopUpMethods.ResolveFlow(options, NoInstaPay, WalletTopUpMethod.MobileWallet).Should().Be(WalletTopUpFlow.MobileWalletSms);
        WalletTopUpMethods.ResolveFlow(options, NoInstaPay, WalletTopUpMethod.Fawry).Should().Be(WalletTopUpFlow.FawryReference);
    }

    [Fact]
    public void InstaPay_is_a_manual_transfer_only_when_a_receiver_is_configured()
    {
        var options = TestData.ValidOptions();

        WalletTopUpMethods.ResolveFlow(options, NoInstaPay, WalletTopUpMethod.InstaPay).Should().BeNull();

        var configured = new InstaPaySettings { ReceiverAddress = "someone@instapay" };
        WalletTopUpMethods.ResolveFlow(options, configured, WalletTopUpMethod.InstaPay).Should().Be(WalletTopUpFlow.InstaPayTransfer);
    }

    [Fact]
    public void Available_methods_are_listed_in_the_fixed_display_order()
    {
        var options = TestData.ValidOptions();
        var instaPay = new InstaPaySettings { ReceiverAddress = "someone@instapay" };

        WalletTopUpMethods.Available(options, instaPay).Should().Equal(
            WalletTopUpMethod.Card,
            WalletTopUpMethod.MobileWallet,
            WalletTopUpMethod.InstaPay,
            WalletTopUpMethod.Fawry);
    }
}
