namespace Gam3eya.Domain.Enums;

public enum PaymentMethod
{
    Cash,
    VodafoneCash,
    CreditCard,
    /// <summary>Paid from the member's internal Gam3eya wallet balance - see PayInstallmentFromWalletCommand.</summary>
    Wallet,
    Other
}
