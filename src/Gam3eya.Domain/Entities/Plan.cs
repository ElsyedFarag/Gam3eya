using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// A purchasable (or default/free) subscription tier. Limits are nullable
/// so "unlimited" doesn't need a magic number (int.MaxValue) sprinkled
/// through every limit check - null simply means the check is skipped.
/// </summary>
public class Plan : BaseAuditableEntity
{
    /// <summary>Stable machine key ("free", "basic", "pro", ...) - referenced by
    /// DataSeeder and by any code that needs "the default plan" without a
    /// magic Guid. Never shown to users; <see cref="Name"/> is what's displayed.</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    public decimal MonthlyPrice { get; set; }
    public decimal YearlyPrice { get; set; }
    public Currency Currency { get; set; } = Currency.EGP;

    /// <summary>Max number of the user's Groups that may be in a non-terminal
    /// status (i.e. not Completed/Cancelled) at once. Null = unlimited.</summary>
    public int? MaxActiveGroups { get; set; }

    /// <summary>Max non-withdrawn GroupMembers per Group the user owns. Null = unlimited.</summary>
    public int? MaxMembersPerGroup { get; set; }

    /// <summary>Gates the Paymob online-checkout flow for group contributions
    /// (InitiateGatewayPayment) - lower tiers may be cash/manual-only.</summary>
    public bool AllowOnlinePayments { get; set; } = true;

    /// <summary>Gates WhatsApp/SMS delivery of notifications via ExternalMessageDispatcher.</summary>
    public bool AllowExternalNotifications { get; set; } = true;

    /// <summary>The plan every new user starts on, and the plan the expiry
    /// sweep falls back to once a paid subscription lapses. Exactly one
    /// Plan should have this set - see DataSeeder.</summary>
    public bool IsDefault { get; set; }

    /// <summary>Whether this plan is currently purchasable/visible on the
    /// pricing page. Deactivating a plan never affects users already on it.</summary>
    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }

    public ICollection<Subscription> Subscriptions { get; set; } = [];
}
