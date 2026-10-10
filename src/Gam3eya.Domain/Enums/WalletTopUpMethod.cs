namespace Gam3eya.Domain.Enums;

/// <summary>
/// How a member chooses to pay for a wallet top-up. Not persisted - it only
/// decides which Paymob integration is offered at checkout (see
/// WalletTopUpMethods); the wallet is credited the same way whatever was used.
/// </summary>
public enum WalletTopUpMethod
{
    /// <summary>Visa / Mastercard / Meeza - the original (and default) method.</summary>
    Card,

    /// <summary>
    /// Mobile wallets: Vodafone Cash, Orange Cash, e& (Etisalat) Cash, WE Pay. Paymob has ONE
    /// "Mobile Wallets" integration for all of them - the wallet's own page works out the
    /// network from the phone number - so this is a single option, not one per network.
    /// </summary>
    MobileWallet,

    /// <summary>InstaPay - only offered once Paymob enables it for the account (Paymob:InstapayIntegrationId).</summary>
    InstaPay,

    /// <summary>Fawry - Paymob "Kiosk": the customer gets a reference number and pays at an outlet, possibly days later.</summary>
    Fawry,
}
