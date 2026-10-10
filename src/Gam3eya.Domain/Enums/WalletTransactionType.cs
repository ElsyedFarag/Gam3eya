namespace Gam3eya.Domain.Enums;

public enum WalletTransactionType
{
    TopUp,
    Withdrawal,
    InstallmentPayment,
    Refund,
    /// <summary>A settled Payout credited straight into the beneficiary's wallet - see PayoutWalletCredit.</summary>
    PayoutCredit
}
