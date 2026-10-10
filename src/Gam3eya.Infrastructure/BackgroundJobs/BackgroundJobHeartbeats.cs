using System.Collections.Concurrent;
using Gam3eya.Application.Common.Interfaces;

namespace Gam3eya.Infrastructure.BackgroundJobs;

/// <summary>Singleton, thread-safe. See <see cref="IBackgroundJobHeartbeats"/>.</summary>
public sealed class BackgroundJobHeartbeats : IBackgroundJobHeartbeats
{
    private sealed record Entry(TimeSpan Interval, TimeSpan InitialDelay, DateTime RegisteredAtUtc, DateTime? LastSuccessAtUtc);

    private readonly ConcurrentDictionary<string, Entry> _entries = new();

    public void Register(string job, TimeSpan interval, TimeSpan initialDelay) =>
        _entries.TryAdd(job, new Entry(interval, initialDelay, DateTime.UtcNow, null));

    public void Beat(string job) =>
        _entries.AddOrUpdate(
            job,
            _ => new Entry(TimeSpan.FromMinutes(5), TimeSpan.Zero, DateTime.UtcNow, DateTime.UtcNow), // beat before Register: shouldn't happen
            (_, existing) => existing with { LastSuccessAtUtc = DateTime.UtcNow });

    public IReadOnlyList<JobHeartbeat> Snapshot() =>
        _entries
            .Select(kv => new JobHeartbeat(kv.Key, kv.Value.Interval, kv.Value.InitialDelay, kv.Value.RegisteredAtUtc, kv.Value.LastSuccessAtUtc))
            .ToList();
}
