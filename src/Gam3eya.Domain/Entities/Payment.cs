using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

public class Payment : BaseAuditableEntity
{
    public Guid GroupId { get; set; }
    public Guid GroupMemberId { get; set; }
    public decimal Amount { get; set; }
    public DateTime PaymentDate { get; set; } = DateTime.UtcNow;
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash; // Cash, VodafoneCash, CreditCard, Other
    public string? ReferenceNumber { get; set; }
    public string? Notes { get; set; }
    public Guid RecordedByUserId { get; set; }
    public ApplicationUser RecordedByUser { get; set; } = null!;
    public Group Group { get; set; } = null!;
    public GroupMember GroupMember { get; set; } = null!;

    // A Payment is never deleted (business rule). Financial corrections are
    // done via reversal instead of Delete, so a reversed payment stays in
    // the table for audit/history purposes with its effect on Installments
    // undone.
    public bool IsReversed { get; set; } = false;
    public DateTime? ReversedAt { get; set; }
    public Guid? ReversedByUserId { get; set; }
    public string? ReversalReason { get; set; }
    public ApplicationUser? ReversedByUser { get; set; }

    public ICollection<PaymentAllocation> PaymentAllocations { get; set; } = new List<PaymentAllocation>();

    /// <summary>
    /// SQL Server rowversion concurrency token - see
    /// <see cref="Installment.RowVersion"/> for why Payment needs one too:
    /// a reversal racing a fresh read of the same Payment must not silently
    /// overwrite each other's changes.
    /// </summary>
    public byte[] RowVersion { get; set; } = null!;
}
