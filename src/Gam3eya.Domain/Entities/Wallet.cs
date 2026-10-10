using Gam3eya.Domain.Common;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// One row per user - a denormalized cache of "sum of every
/// WalletTransaction.Amount for this user", kept in sync by
/// WalletLedger.ApplyAsync (the only code path that's ever allowed to
/// change Balance - see that class). WalletTransaction is the actual
/// source of truth/audit trail; this exists purely so reading a
/// balance doesn't mean summing a growing table on every request.
/// </summary>
public class Wallet : BaseAuditableEntity
{
    public Guid UserId { get; set; }

    public decimal Balance { get; set; }

    public string Currency { get; set; } = "EGP";

    /// <summary>
    /// Optimistic-concurrency token - two concurrent debits (e.g. a
    /// withdrawal request racing an installment payment) must never
    /// both read the same Balance and independently decide it covers
    /// their own amount; this bounces the second writer instead so it
    /// re-reads the fresh balance and re-checks.
    /// </summary>
    public byte[] RowVersion { get; set; } = null!;

    public ApplicationUser User { get; set; } = null!;
}
