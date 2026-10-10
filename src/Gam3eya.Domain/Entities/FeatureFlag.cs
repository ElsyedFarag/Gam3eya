using Gam3eya.Domain.Common;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// A runtime switch for a feature, so a new capability can be shipped dark,
/// turned on for staff first, then rolled out to a growing share of users -
/// and switched off instantly if it misbehaves - without a redeploy.
/// </summary>
public class FeatureFlag : BaseAuditableEntity
{
    /// <summary>Stable code-facing identifier, lowercase-kebab (e.g. "instant-payouts").</summary>
    public string Key { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>Master switch. When false the feature is off for everyone, whatever the other fields say.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// 0-100: the share of signed-in users who get the feature while
    /// <see cref="IsEnabled"/> is true. Assignment is deterministic per
    /// (flag, user), so a user doesn't flip in and out between requests, and
    /// raising the percentage only ever ADDS users.
    /// </summary>
    public int RolloutPercentage { get; set; }

    /// <summary>When true only Admin/SuperAdmin accounts get the feature (internal dogfooding); the percentage is ignored.</summary>
    public bool AdminsOnly { get; set; }
}
