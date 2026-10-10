namespace Gam3eya.Application.Features.Monitoring.Dtos;

/// <param name="Job">Which part of the system (e.g. "ExternalMessages", "WalletWithdrawals").</param>
/// <param name="Code">Stable machine code for the condition, used for de-duplication ("Backlog", "RecentFailures", ...).</param>
/// <param name="Detail">Human readable numbers. Never contains personal data (no names, phones, emails).</param>
public record BackgroundHealthFinding(string Job, string Code, string Detail);

public record BackgroundJobStatus(
    string Job,
    int IntervalSeconds,
    DateTime? LastSuccessAtUtc,
    bool Stalled);

public record BackgroundHealthReport(
    DateTime CheckedAtUtc,
    IReadOnlyList<BackgroundHealthFinding> Findings,
    IReadOnlyList<BackgroundJobStatus> Jobs)
{
    public bool Healthy => Findings.Count == 0;
}
