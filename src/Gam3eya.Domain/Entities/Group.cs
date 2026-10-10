using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

public class Group : BaseAuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal ContributionAmount { get; set; }
    public Frequency Frequency { get; set; } // Weekly, BiWeekly, Monthly
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public Currency Currency { get; set; } = Currency.EGP; // USD, EUR, GBP, EGP
    public Status Status { get; set; } = Status.Draft; // Draft, Pending, Active, Paused, Completed, Cancelled

    public ICollection<GroupMember> Members { get; set; } = [];
    public ICollection<GroupCycle> Cycles { get; set; } = [];
    public ICollection<Installment> Installments { get; set; } = [];
    public ICollection<Payment> Payments { get; set; } = [];
}
