using Gam3eya.Contracts.Options;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Wallet.Common
{
    public enum WalletTopUpFlow
    {
        /// <summary>Redirect to Paymob's hosted checkout page.</summary>
        PaymobCheckout,

        /// <summary>Manual InstaPay transfer confirmed with a reference number and an admin.</summary>
        InstaPayTransfer,

        /// <summary>In-app screen: enter the wallet number -> Paymob's wallet flow sends an SMS payment link.</summary>
        MobileWalletSms,

        /// <summary>In-app screen: generate a Fawry reference code and pay it at any Fawry outlet.</summary>
        FawryReference,
    }

    /// <summary>
    /// The single place that maps a member-facing top-up method to the Paymob
    /// integration id configured for it. A method whose id is 0 (not set up on
    /// this server / Paymob account) is not available - it is neither listed
    /// nor accepted, so a member can never be sent to a checkout that Paymob
    /// would reject.
    /// </summary>
    public static class WalletTopUpMethods
    {
        /// <summary>
        /// Card / wallet / Fawry (and InstaPay once Paymob offers it) all go through
        /// a Paymob-hosted checkout. InstaPay before that is a manual transfer the
        /// member confirms with a reference number (InstaPayTransfer).
        /// </summary>
        public static WalletTopUpFlow? ResolveFlow(PaymobOptions paymob, InstaPaySettings instaPay, WalletTopUpMethod method)
        {
            if (method == WalletTopUpMethod.InstaPay && paymob.InstapayIntegrationId <= 0)
            {
                return instaPay.IsConfigured ? WalletTopUpFlow.InstaPayTransfer : null;
            }

            if (ResolveIntegrationId(paymob, method) is null)
            {
                return null;
            }

            // The two in-app screens call Paymob's direct Accept API, which needs the legacy
            // API key; without it these methods use the hosted checkout instead.
            var hasApiKey = !string.IsNullOrWhiteSpace(paymob.ApiKey);

            return method switch
            {
                WalletTopUpMethod.MobileWallet when hasApiKey => WalletTopUpFlow.MobileWalletSms,
                WalletTopUpMethod.Fawry when hasApiKey => WalletTopUpFlow.FawryReference,
                _ => WalletTopUpFlow.PaymobCheckout,
            };
        }

        /// <summary>
        /// THE mapping from a member-facing method to a Paymob integration id - every code path that
        /// talks to Paymob for a wallet top-up (hosted checkout, in-app mobile wallet, in-app Fawry)
        /// must resolve its id here, so the mapping can never disagree between two places.
        ///
        ///   Card         -> Paymob:IntegrationId          ("Online Card")
        ///   MobileWallet -> Paymob:WalletIntegrationId    ("Mobile Wallet" - Vodafone Cash, Orange Cash, e&amp; and WE Pay
        ///                                                  are NOT separate integrations; the network is worked out from
        ///                                                  the wallet phone number)
        ///   Fawry        -> Paymob:KioskIntegrationId     ("Kiosk", reference code paid at a Fawry outlet)
        ///   InstaPay     -> Paymob:InstapayIntegrationId  (0 until Paymob enables it; a manual flow is used meanwhile)
        ///
        /// There is deliberately no "Cash Collection" method: a Paymob Cash Collection integration is a
        /// different product (cash collected by a courier) and is not used by this application.
        /// </summary>
        public static int? ResolveIntegrationId(PaymobOptions options, WalletTopUpMethod method)
        {
            var id = method switch
            {
                WalletTopUpMethod.Card => options.IntegrationId,
                WalletTopUpMethod.MobileWallet => options.WalletIntegrationId,
                WalletTopUpMethod.InstaPay => options.InstapayIntegrationId,
                WalletTopUpMethod.Fawry => options.KioskIntegrationId,
                _ => 0,
            };

            return id > 0 ? id : null;
        }

        /// <summary>A deferred method is paid later, away from the browser (Fawry) - no redirect back, the wallet is credited whenever the customer pays.</summary>
        public static bool IsDeferred(WalletTopUpMethod method) => method == WalletTopUpMethod.Fawry;

        /// <summary>The order the methods are shown to the member (an explicit list, so reordering the enum can never reshuffle the UI).</summary>
        private static readonly WalletTopUpMethod[] DisplayOrder =
        [
            WalletTopUpMethod.Card,
            WalletTopUpMethod.MobileWallet,
            WalletTopUpMethod.InstaPay,
            WalletTopUpMethod.Fawry,
        ];

        public static IReadOnlyList<WalletTopUpMethod> Available(PaymobOptions paymob, InstaPaySettings instaPay) =>
            DisplayOrder
                .Where(m => ResolveFlow(paymob, instaPay, m) is not null)
                .ToList();
    }
}
