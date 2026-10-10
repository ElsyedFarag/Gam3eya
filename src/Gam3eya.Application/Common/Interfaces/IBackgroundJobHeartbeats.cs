namespace Gam3eya.Application.Common.Interfaces;

/// <summary>
/// Each background job reports "I completed a sweep" here. A job that crashes loudly is already
/// visible (its sweep logs an Error), but one that quietly STOPS - a hung SMTP call, a deadlock, a
/// loop that died - produces no error at all. The watchdog reads these timestamps to catch that.
/// In-memory per instance by design: every instance runs every job.
/// </summary>
public interface IBackgroundJobHeartbeats
{
    void Register(string job, TimeSpan interval, TimeSpan initialDelay);

    /// <summary>Call after a sweep finished WITHOUT throwing.</summary>
    void Beat(string job);

    IReadOnlyList<JobHeartbeat> Snapshot();
}

public record JobHeartbeat(
    string Job,
    TimeSpan Interval,
    TimeSpan InitialDelay,
    DateTime RegisteredAtUtc,
    DateTime? LastSuccessAtUtc);
