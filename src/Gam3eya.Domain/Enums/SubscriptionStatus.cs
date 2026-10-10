namespace Gam3eya.Domain.Enums;

public enum SubscriptionStatus
{
    /// <summary>Currently within a paid (or default free) period.</summary>
    Active,

    /// <summary>CurrentPeriodEnd passed without a renewal payment - the
    /// expiry sweep has already downgraded the user back to the default
    /// (free) plan by the time this is set.</summary>
    Expired,

    /// <summary>User explicitly canceled - access continues until
    /// CurrentPeriodEnd (already paid for), then the expiry sweep
    /// downgrades to the default plan same as a natural expiry.</summary>
    Canceled
}
