namespace Gam3eya.Application.Common.Interfaces;

/// <summary>
/// Answers "is this feature on for the CURRENT user?". Use it to gate new
/// behaviour in handlers:
/// <code>
/// await _featureFlags.RequireAsync("instant-payouts", cancellationToken);
/// </code>
/// A flag that doesn't exist yet is OFF (fail closed) unless the caller
/// passes a different default - so merging code behind a flag is safe before
/// anyone has created the flag row.
/// </summary>
public interface IFeatureFlagService
{
    Task<bool> IsEnabledAsync(string key, bool defaultValue = false, CancellationToken cancellationToken = default);

    /// <summary>Every flag evaluated for the current user - what the frontend consumes.</summary>
    Task<IReadOnlyDictionary<string, bool>> GetAllForCurrentUserAsync(CancellationToken cancellationToken = default);

    /// <summary>Drops the in-process snapshot so the next read sees fresh data (called after an admin edit).</summary>
    void Invalidate();
}
