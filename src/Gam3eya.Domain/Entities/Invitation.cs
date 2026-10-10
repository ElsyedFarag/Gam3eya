using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

public class Invitation : BaseAuditableEntity
{

    public string Token { get; set; } = null!;

    public DateTime ExpiresAt { get; set; }

    public InvitationStatus Status { get; set; } = InvitationStatus.Pending; // Pending, Accepted, Declined, Expired

    public Guid InvitedUserId { get; set; }

    public ApplicationUser InvitedUser { get; set; } = null!;

    public Guid GroupId { get; set; }

    public Group Group { get; set; } = null!;
}
