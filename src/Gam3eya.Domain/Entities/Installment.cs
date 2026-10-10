using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

public class Installment : BaseAuditableEntity
{
    public Guid GroupCycleId { get; set; }
    public Guid GroupId { get; set; }
    public Guid GroupMemberId { get; set; }

    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; } = 0;
    public decimal RemainingAmount => Amount - PaidAmount;

    public InstallmentStatus Status { get; set; } = InstallmentStatus.Pending; // Pending, Paid, Overdue
    public DateTime DueDate { get; set; }
    public DateTime? PaidAt { get; set; }

    // Reminder/due-date notification tracking - set once each notification
    // actually goes out so the periodic sweep (InstallmentDueNotificationsBackgroundService)
    // never re-sends the same reminder or due-date notice on its next tick.
    public DateTime? ReminderSentAt { get; set; }
    public DateTime? DueNotificationSentAt { get; set; }

    public GroupCycle GroupCycle { get; set; } = null!;
    public Group Group { get; set; } = null!;
    public GroupMember GroupMember { get; set; } = null!;

    public ICollection<PaymentAllocation> PaymentAllocations { get; set; } = new List<PaymentAllocation>();

    /// <summary>
    /// SQL Server rowversion. Set by <c>InstallmentConfiguration</c> as a
    /// concurrency token so two simultaneous payments against the same
    /// installment can't both succeed and silently overpay/misstate
    /// RemainingAmount - the second save fails with
    /// <see cref="Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException"/>.
    /// </summary>
    public byte[] RowVersion { get; set; } = null!;
}
