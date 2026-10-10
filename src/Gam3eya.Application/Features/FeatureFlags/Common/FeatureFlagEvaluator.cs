using System.Security.Cryptography;
using System.Text;

namespace Gam3eya.Application.Features.FeatureFlags.Common;

/// <summary>A flag's rules, detached from EF so it can be cached safely.</summary>
public sealed record FeatureFlagRule(
    string Key,
    bool IsEnabled,
    int RolloutPercentage,
    bool AdminsOnly);

/// <summary>Pure decision logic - no I/O, so it is trivially unit-testable.</summary>
public static class FeatureFlagEvaluator
{
    public static bool IsEnabledFor(FeatureFlagRule rule, Guid? userId, bool isAdmin)
    {
        if (!rule.IsEnabled)
        {
            return false;
        }

        if (rule.AdminsOnly)
        {
            return isAdmin;
        }

        var percentage = Math.Clamp(rule.RolloutPercentage, 0, 100);

        if (percentage >= 100)
        {
            return true;
        }

        // A partial rollout needs a stable identity to bucket on; anonymous
        // callers only ever see fully-launched features.
        if (percentage <= 0 || userId is null)
        {
            return false;
        }

        return Bucket(rule.Key, userId.Value) < percentage;
    }

    /// <summary>
    /// Stable 0-99 bucket for (flag, user). SHA-256 rather than
    /// string.GetHashCode(), which is randomised per process and would
    /// reshuffle everyone on every restart / between instances. Including the
    /// key means each flag gets its own independent slice of users instead of
    /// the same unlucky 10% always going first.
    /// </summary>
    public static int Bucket(string key, Guid userId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{key}:{userId:N}"));
        return (int)(BitConverter.ToUInt32(hash, 0) % 100);
    }
}
