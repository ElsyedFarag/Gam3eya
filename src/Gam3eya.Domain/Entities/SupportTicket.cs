using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// A customer-support conversation between one member and the support
/// staff (SuperAdmin/Admin). The member-facing reference is
/// "TKT-{Number:D6}" - <see cref="Number"/> is a database identity column
/// (separate from the Guid <see cref="BaseEntity.Id"/> used everywhere
/// internally) so it is short, sequential and safe to read out over the
/// phone, without the app having to invent its own numbering scheme and
/// race on it.
/// </summary>
public class SupportTicket : BaseAuditableEntity
{
    public int Number { get; set; }

    public Guid UserId { get; set; }

    public string Subject { get; set; } = null!;

    public SupportTicketCategory Category { get; set; } = SupportTicketCategory.General;

    public SupportTicketPriority Priority { get; set; } = SupportTicketPriority.Normal;

    public SupportTicketStatus Status { get; set; } = SupportTicketStatus.Open;

    public Guid? AssignedToUserId { get; set; }

    public DateTime LastMessageAt { get; set; } = DateTime.UtcNow;

    public bool LastMessageFromStaff { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public DateTime? ClosedAt { get; set; }

    /// <summary>1-5, set once by the ticket's owner after it is Resolved/Closed.</summary>
    public int? Rating { get; set; }

    public string? RatingComment { get; set; }

    public DateTime? RatedAt { get; set; }

    /// <summary>
    /// Optimistic concurrency token - two staff members changing status/
    /// assignment at the same moment (or a member's reply racing a staff
    /// status change) surface as a clean 409 instead of one silently
    /// overwriting the other.
    /// </summary>
    public byte[] RowVersion { get; set; } = null!;

    public ApplicationUser User { get; set; } = null!;

    public ApplicationUser? AssignedToUser { get; set; }

    public ICollection<SupportTicketMessage> Messages { get; set; } = new List<SupportTicketMessage>();
}
