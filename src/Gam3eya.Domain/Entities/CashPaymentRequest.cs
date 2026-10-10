using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// A member's (or their active guarantor's) claim to have paid cash, held
/// in <see cref="CashPaymentRequestStatus.PendingConfirmation"/> until an
/// Owner/Manager/Collector who is NOT the requester confirms the money was
/// actually received. This exists so a plain Member can self-service a
/// cash payment claim without being able to unilaterally mark their own
/// Installments as paid - the same fraud concern
/// <see cref="Payment"/>/<see cref="Guarantor"/> already guard against
/// elsewhere in this model. Confirming/rejecting never edits this row's
/// Amount/AllocationsJson after the fact - a wrong request is Rejected and
/// re-submitted, not silently corrected, so the audit trail always matches
/// what the member actually claimed.
/// </summary>
public class CashPaymentRequest : BaseAuditableEntity
{
    public Guid GroupId { get; set; }
    public Guid GroupMemberId { get; set; }

    /// <summary>
    /// Who submitted the claim - the member themselves, or an active
    /// Guarantor for them (same actors <see cref="Payment.RecordedByUserId"/>
    /// would otherwise be for a self-service Payment).
    /// </summary>
    public Guid RequestedByUserId { get; set; }

    public decimal Amount { get; set; }

    /// <summary>
    /// JSON-serialized <c>List&lt;PaymentAllocationRequestItem&gt;</c> -
    /// the installment split the requester proposed. Re-validated in full
    /// against each installment's actual remaining balance again at
    /// confirmation time (not just at request time), since time passes
    /// between the two and another payment could have landed on the same
    /// installment meanwhile.
    /// </summary>
    public string AllocationsJson { get; set; } = "[]";

    /// <summary>Free-text note from the requester - e.g. "دفعت للأستاذ محمد يوم الخميس".</summary>
    public string? Notes { get; set; }

    public CashPaymentRequestStatus Status { get; set; } = CashPaymentRequestStatus.PendingConfirmation;

    /// <summary>Set once Status becomes Confirmed - the Payment this request produced.</summary>
    public Guid? PaymentId { get; set; }
    public Guid? ConfirmedByUserId { get; set; }
    public DateTime? ConfirmedAt { get; set; }

    public Guid? RejectedByUserId { get; set; }
    public DateTime? RejectedAt { get; set; }
    public string? RejectionReason { get; set; }

    public DateTime? CancelledAt { get; set; }

    public Group Group { get; set; } = null!;
    public GroupMember GroupMember { get; set; } = null!;
    public ApplicationUser RequestedByUser { get; set; } = null!;
    public Payment? Payment { get; set; }
    public ApplicationUser? ConfirmedByUser { get; set; }
    public ApplicationUser? RejectedByUser { get; set; }

    /// <summary>
    /// Concurrency token - guards against two collectors confirming (or a
    /// confirm racing a reject/cancel on) the same request at once, the
    /// same way <see cref="Installment.RowVersion"/> guards double-payment.
    /// </summary>
    public byte[] RowVersion { get; set; } = null!;
}
