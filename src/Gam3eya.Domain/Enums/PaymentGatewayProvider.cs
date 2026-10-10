namespace Gam3eya.Domain.Enums;

/// <summary>
/// Paymob is the only online gateway, but this stays an enum (not a string
/// literal scattered around the codebase) so a second provider can be added
/// later without touching every call site.
/// </summary>
public enum PaymentGatewayProvider
{
    Paymob,

    /// <summary>
    /// Paymob "direct" mobile-wallet payment: the member enters their wallet number in the
    /// app and Paymob's wallet flow sends them an SMS/payment link (see
    /// StartMobileWalletPaymentCommand). Confirmed by the same Paymob webhook as Paymob.
    /// Stored as text, so no migration.
    /// </summary>
    PaymobWallet,

    /// <summary>
    /// Paymob "direct" kiosk payment: the app shows a Fawry reference code the member pays at
    /// any Fawry outlet (see CreateFawryReferenceCommand). Confirmed by the same Paymob
    /// webhook as Paymob. Stored as text, so no migration.
    /// </summary>
    PaymobKiosk,

    /// <summary>
    /// Not a gateway: a manual InstaPay transfer that the member confirms with
    /// the transfer's reference number and an admin verifies (see
    /// SubmitInstaPayReferenceCommand / ReviewInstaPayTopUpCommand). Only used
    /// by WalletTopUpTransaction. Stored as text, so no migration.
    /// </summary>
    InstaPay
}
