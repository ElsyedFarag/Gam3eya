namespace Gam3eya.Domain.Enums;

/// <summary>
/// How a member wants their wallet withdrawal request paid out - the
/// options a member is offered are deliberately this fixed, small set
/// (not free text) so admins reviewing WalletWithdrawalRequest.Destination
/// know its expected shape before opening it: an email for PayPal, a
/// phone number for the mobile-wallet/Instapay options, or a URL for an
/// Instapay payment link. See RequestWalletWithdrawalCommandValidator for
/// the per-method format checks on Destination.
/// </summary>
public enum WithdrawalMethod
{
    /// <summary>Destination is a PayPal email address.</summary>
    PayPal,

    /// <summary>
    /// Any mobile wallet - Vodafone Cash, Orange Cash, Etisalat/WE Cash,
    /// a bank wallet, etc. Destination is the wallet's phone number.
    /// </summary>
    MobileWallet,

    /// <summary>Instapay by the recipient's phone number.</summary>
    InstapayPhone,

    /// <summary>Instapay by a payment link (ipn.eg/... or similar).</summary>
    InstapayLink,
}
