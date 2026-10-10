using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// One row per user - their current subscription state (every user is
/// their own tenant/organizer, per the simplified single-user-tenant
/// model). Created lazily on first access to the default plan; from then
/// on it's updated in place as the user subscribes/renews/upgrades/
/// cancels/expires. The history of what was actually paid for lives in
/// <see cref="SubscriptionPaymentTransaction"/> - this row is deliberately
/// denormalized so a limit check (MaxActiveGroups/MaxMembersPerGroup) is a
/// single indexed lookup by UserId, not a join across payment history.
/// </summary>
public class Subscription : BaseAuditableEntity
{
    public Guid UserId { get; set; }
    public Guid PlanId { get; set; }

    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;
    public BillingCycle BillingCycle { get; set; } = BillingCycle.Monthly;

    public DateTime CurrentPeriodStart { get; set; } = DateTime.UtcNow;

    /// <summary>For the default free plan this is set far in the future
    /// (see DataSeeder/SubscriptionLimitGuard) so the expiry sweep never
    /// touches it - only a genuinely paid period has a real end date.</summary>
    public DateTime CurrentPeriodEnd { get; set; } = DateTime.UtcNow;

    /// <summary>Set when the user explicitly cancels. Access continues
    /// until CurrentPeriodEnd (already paid for) - this only suppresses
    /// the renewal reminder, it doesn't end access early.</summary>
    public DateTime? CanceledAt { get; set; }

    /// <summary>Dedup flag for the "your subscription is expiring soon"
    /// reminder - same pattern as Installment.ReminderSentAt. Reset to
    /// null on every successful renewal/upgrade.</summary>
    public DateTime? ExpiryReminderSentAt { get; set; }

    public ApplicationUser User { get; set; } = null!;
    public Plan Plan { get; set; } = null!;

    /// <summary>Concurrency token - guards against a renewal webhook and a
    /// manual cancel (or two racing webhook deliveries) updating the same
    /// row concurrently.</summary>
    public byte[] RowVersion { get; set; } = null!;
}
