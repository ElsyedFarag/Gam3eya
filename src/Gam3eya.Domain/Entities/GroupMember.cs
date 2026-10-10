using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

public class GroupMember : BaseAuditableEntity
{
    public Guid GroupId { get; set; }
    public Guid UserId { get; set; }
    public GroupMemberRole Role { get; set; } = GroupMemberRole.Member; // Owner, Manager, Collector, Member, Viewer
    public DateTime JoinDate { get; set; } = DateTime.UtcNow;
    public GroupMemberStatus Status { get; set; } = GroupMemberStatus.Active; // Active, Suspended, Withdrawn, Completed
    public int CollectionOrder { get; set; } = 0;
    public decimal ContributionAmount { get; set; } = 0;

    public ApplicationUser User { get; set; } = null!;
    public Group Group { get; set; } = null!;
    public ICollection<Installment> Installments { get; set; } = new List<Installment>();
}
