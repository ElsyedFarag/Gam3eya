using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

public class Payout : BaseAuditableEntity
{
    public Guid GroupId { get; set; }
    public Guid GroupCycleId { get; set; }
    public Guid BeneficiaryMemberId { get; set; }

    public decimal Amount { get; set; }

    public DateTime PayoutDate { get; set; } = DateTime.UtcNow;

    public PayoutStatus Status { get; set; } = PayoutStatus.Pending;

    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;

    public string? ReferenceNumber { get; set; }

    public string? Notes { get; set; }

    /// <summary>
    /// The mobile wallet number a beneficiary-initiated Vodafone Cash
    /// disbursement was (or is being) sent to - set by
    /// RequestPayoutCommandHandler, left null for the manual/Cash/
    /// CreditCard/Other paths handled by PayPayoutCommandHandler. Kept
    /// on the Payout itself (not just on PayoutGatewayTransaction) so
    /// it's visible at a glance without joining to the transaction log,
    /// and so a retry after a Failed attempt can prefill/compare it.
    /// </summary>
    public string? RecipientWalletNumber { get; set; }

    // Nullable: a Payout starts life Pending (created elsewhere, e.g. cycle
    // generation) with nobody having "recorded" it yet. It's only set once
    // the Pay action actually disburses the money - the same moment
    // Payment.RecordedByUserId is set for a Payment.
    public Guid? RecordedByUserId { get; set; }

    // Payouts are never deleted either (same rule as Payments). A Pending
    // payout that shouldn't go out is Cancelled instead, with the reason
    // kept for audit/history.
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledByUserId { get; set; }
    public string? CancellationReason { get; set; }

    public Group Group { get; set; } = null!;
    public GroupCycle GroupCycle { get; set; } = null!;
    public GroupMember BeneficiaryMember { get; set; } = null!;
    public ApplicationUser? RecordedByUser { get; set; }
    public ApplicationUser? CancelledByUser { get; set; }

    /// <summary>
    /// SQL Server rowversion concurrency token - prevents e.g. a Pay and a
    /// Cancel on the same Payout racing each other and both succeeding.
    /// </summary>
    public byte[] RowVersion { get; set; } = null!;
}