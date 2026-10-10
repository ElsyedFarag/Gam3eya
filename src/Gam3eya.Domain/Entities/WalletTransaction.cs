using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// One immutable ledger line - the actual source of truth behind
/// Wallet.Balance (see that entity's doc comment). Never updated or
/// deleted once written, same "no deletion of financial records"
/// principle as Payment/Installment - a mistaken top-up or debit is
/// corrected with an offsetting Refund entry, never by editing history.
/// </summary>
public class WalletTransaction : BaseAuditableEntity
{
    public Guid UserId { get; set; }

    public WalletTransactionType Type { get; set; }

    /// <summary>Signed: positive for TopUp/Refund, negative for Withdrawal/InstallmentPayment - so summing this column directly reproduces Wallet.Balance.</summary>
    public decimal Amount { get; set; }

    /// <summary>Wallet.Balance immediately after this entry was applied - a point-in-time snapshot for the transaction-history UI, so it can show a running balance without recomputing a prefix sum client-side.</summary>
    public decimal BalanceAfter { get; set; }

    public string Description { get; set; } = string.Empty;

    /// <summary>Id of whatever this entry relates to (a WalletTopUpTransaction, Payment, or WalletWithdrawalRequest) - loosely typed on purpose, since which table it points into is implied by Type rather than a real foreign key.</summary>
    public Guid? ReferenceId { get; set; }

    public ApplicationUser User { get; set; } = null!;
}
