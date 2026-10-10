namespace Gam3eya.Infrastructure.BackgroundJobs;

/// <summary>
/// Decides whether a finding should alert NOW. Rules:
///  - first time a problem is seen            -> alert;
///  - still present within the cooldown        -> stay quiet (one page, not one every 5 minutes);
///  - still present after the cooldown         -> remind;
///  - gone for one check, then back            -> alert again immediately (a fixed-then-recurring
///    problem is news, not a repeat).
/// Pure logic with an injectable clock so it is unit-testable.
/// </summary>
public sealed class AlertCooldownTracker
{
    private readonly TimeSpan _cooldown;
    private readonly Dictionary<string, DateTime> _lastAlertedUtc = new();

    public AlertCooldownTracker(TimeSpan cooldown) => _cooldown = cooldown;

    /// <summary>Pass every finding key currently present; returns the ones that should alert now.</summary>
    public IReadOnlyList<string> Evaluate(IReadOnlyCollection<string> presentKeys, DateTime nowUtc)
    {
        // Problems that disappeared are forgotten, so their return alerts right away.
        foreach (var gone in _lastAlertedUtc.Keys.Where(k => !presentKeys.Contains(k)).ToList())
        {
            _lastAlertedUtc.Remove(gone);
        }

        var toAlert = new List<string>();
        foreach (var key in presentKeys)
        {
            if (!_lastAlertedUtc.TryGetValue(key, out var last) || nowUtc - last >= _cooldown)
            {
                _lastAlertedUtc[key] = nowUtc;
                toAlert.Add(key);
            }
        }

        return toAlert;
    }
}
