using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Wallet.Common
{
    /// <summary>
    /// The in-app wallet/Fawry screens need to remember "did we already open a payment for this
    /// top-up?" - and, for Fawry, the reference code - without a schema change. While the top-up
    /// is Pending that is kept in ProviderTransactionId as a prefixed marker (a real Paymob
    /// transaction id replaces it when the webhook completes/fails the payment; markers can never
    /// collide with those numeric ids, and each carries something unique, because that column has a
    /// unique index):
    ///
    ///   null                  nothing started yet
    ///   "wallet-init:{id}"    / "fawry-init:{id}"   a start is in flight (guards a double click)
    ///   "wallet:{paymobId}"                          SMS payment link requested
    ///   "fawry:{billReference}"                      Fawry reference issued
    /// </summary>
    public static class NativeTopUpMarkers
    {
        public const string WalletInit = "wallet-init:";
        public const string FawryInit = "fawry-init:";
        public const string WalletStarted = "wallet:";
        public const string FawryReference = "fawry:";

        /// <summary>How long an "init" marker blocks a retry before it is treated as a crashed attempt.</summary>
        public static readonly TimeSpan InitStaleAfter = TimeSpan.FromMinutes(2);

        public static bool IsInit(string? marker) =>
            marker is not null
            && (marker.StartsWith(WalletInit, StringComparison.Ordinal) || marker.StartsWith(FawryInit, StringComparison.Ordinal));

        public static bool IsStarted(string? marker) =>
            marker is not null
            && (marker.StartsWith(WalletStarted, StringComparison.Ordinal) || marker.StartsWith(FawryReference, StringComparison.Ordinal));

        public static string? ReadFawryReference(string? marker) =>
            marker is not null && marker.StartsWith(FawryReference, StringComparison.Ordinal)
                ? marker[FawryReference.Length..]
                : null;

        public static bool IsNative(PaymentGatewayProvider provider) =>
            provider is PaymentGatewayProvider.PaymobWallet or PaymentGatewayProvider.PaymobKiosk;

        /// <summary>AwaitingStart | Starting | AwaitingPayment | Completed | Failed</summary>
        public static string Stage(PaymentGatewayTransactionStatus status, string? marker) => status switch
        {
            PaymentGatewayTransactionStatus.Completed => "Completed",
            PaymentGatewayTransactionStatus.Failed => "Failed",
            _ when IsStarted(marker) => "AwaitingPayment",
            _ when IsInit(marker) => "Starting",
            _ => "AwaitingStart",
        };
    }
}
