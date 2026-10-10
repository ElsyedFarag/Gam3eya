namespace Gam3eya.Contracts.Constants;

/// <summary>
/// Stable machine keys for the seeded plans - see DataSeeder.SeedPlansAsync
/// for where these are actually created. Referenced instead of a magic
/// string/Guid anywhere code needs "the default (free) plan" specifically
/// (e.g. SubscriptionLimitGuard when lazily creating a first-time
/// Subscription row, or the expiry sweep falling back after a lapse).
/// </summary>
public static class PlanCodes
{
    public const string Free = "free";
    public const string Basic = "basic";
    public const string Pro = "pro";
}
