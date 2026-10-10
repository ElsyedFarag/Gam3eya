using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// One person (<see cref="GuarantorUserId"/>) vouching for a specific
/// <see cref="GroupMember"/>'s installments in one group. Requires the
/// guarantor's own consent before it takes effect (<see cref="GuarantorStatus.PendingConsent"/>
/// -> <see cref="GuarantorStatus.Active"/>) - nobody can be made liable for
/// someone else's payments without agreeing to it.
///
/// "Liable" here means two concrete things elsewhere in the system, not a
/// legal obligation this app enforces on its own:
///  1. An Active guarantor is authorized to record payments on the
///     guaranteed member's behalf (see PaymentAuthorizationGuard), even
///     without being a Collector/Manager/Owner of the group.
///  2. An Active guarantor is notified whenever the guaranteed member's
///     installment becomes Overdue (see MarkOverdueInstallmentsCommandHandler),
///     so they can step in.
/// </summary>
public class Guarantor : BaseAuditableEntity
{
    public Guid GroupId { get; set; }
    public Guid GroupMemberId { get; set; }
    public Guid GuarantorUserId { get; set; }
    public Guid RequestedByUserId { get; set; }

    public GuarantorStatus Status { get; set; } = GuarantorStatus.PendingConsent;

    public DateTime? RespondedAt { get; set; }
    public string? RejectionReason { get; set; }

    public DateTime? RevokedAt { get; set; }
    public Guid? RevokedByUserId { get; set; }
    public string? RevocationReason { get; set; }

    public Group Group { get; set; } = null!;
    public GroupMember GroupMember { get; set; } = null!;
    public ApplicationUser GuarantorUser { get; set; } = null!;
    public ApplicationUser RequestedByUser { get; set; } = null!;
    public ApplicationUser? RevokedByUser { get; set; }

    /// <summary>Concurrency token - guards against a double-click accept/reject racing, or an accept racing a revoke.</summary>
    public byte[] RowVersion { get; set; } = null!;
}
