using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

public class GroupCycle : BaseAuditableEntity
{
    public Guid GroupId { get; set; }
    public int CycleNumber { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime DueDate { get; set; }
    public Guid BeneficiaryMemberId { get; set; }
    public decimal ExpectedPayoutAmount { get; set; }
    public GroupCycleStatus Status { get; set; } = GroupCycleStatus.Pending; // Pending, Active, Completed, Cancelled
    public Group Group { get; set; } = null!;
    public GroupMember BeneficiaryMember { get; set; } = null!;
    public ICollection<Installment> Installments { get; set; } = [];
}
