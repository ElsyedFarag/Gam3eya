using Gam3eya.API.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Gam3eya.API.Controllers;

/// <summary>
/// Public service status for the /status page: "is Gam3eya working, and if
/// not, which part?". Anonymous by design - people need it exactly when they
/// can't log in - so it exposes ONLY a coarse state per component. Never
/// exception messages, hostnames, versions, counts or timings from the health
/// checks.
///
/// Results are cached for 30 seconds: the Paymob check makes an outbound call,
/// and an unauthenticated endpoint must not be a way to make the server hammer
/// the database or a third party.
/// </summary>
[Route("api/status")]
[AllowAnonymous]
public class StatusController : ApiControllerBase
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static StatusSnapshot? _snapshot;
    private static DateTime _snapshotAtUtc;

    private readonly HealthCheckService _healthChecks;

    public StatusController(HealthCheckService healthChecks)
    {
        _healthChecks = healthChecks;
    }

    [HttpGet]
    [ProducesResponseType(typeof(StatusSnapshot), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        // Always 200 with the state in the body: a status page must keep
        // answering while things are broken, and monitors that alert on
        // non-2xx are served by /health/ready instead.
        Response.Headers.CacheControl = "public, max-age=15";
        return Success(await GetSnapshotAsync(cancellationToken), "Status retrieved successfully.");
    }

    private async Task<StatusSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
    {
        if (_snapshot is { } fresh && DateTime.UtcNow - _snapshotAtUtc < CacheDuration)
        {
            return fresh;
        }

        await Gate.WaitAsync(cancellationToken);
        try
        {
            if (_snapshot is { } again && DateTime.UtcNow - _snapshotAtUtc < CacheDuration)
            {
                return again;
            }

            // Bounded so a hanging dependency can't hang the status page too.
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));

            HealthReport? report = null;
            try
            {
                report = await _healthChecks.CheckHealthAsync(
                    check => check.Tags.Contains("ready") || check.Tags.Contains("diagnostics"),
                    timeout.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Health checks timed out: treated as "unknown" below.
            }

            _snapshot = Build(report);
            _snapshotAtUtc = DateTime.UtcNow;
            return _snapshot;
        }
        finally
        {
            Gate.Release();
        }
    }

    private static StatusSnapshot Build(HealthReport? report)
    {
        string StateOf(string checkName, string unhealthyAs)
        {
            if (report is null || !report.Entries.TryGetValue(checkName, out var entry))
            {
                return unhealthyAs; // a check that didn't answer counts as down
            }

            return entry.Status switch
            {
                HealthStatus.Healthy => StatusStates.Operational,
                HealthStatus.Degraded => StatusStates.Degraded,
                _ => unhealthyAs,
            };
        }

        // "api" is operational by construction: this very response proves the
        // application is up and serving requests.
        var database = StateOf("database", StatusStates.Outage);
        // Card payments are one feature, not the whole platform: Paymob being
        // down is "degraded" (wallet, groups, cash payments still work).
        var payments = StateOf("paymob", StatusStates.Degraded);

        var components = new[]
        {
            new StatusComponent("api", "التطبيق", StatusStates.Operational),
            new StatusComponent("database", "قاعدة البيانات والحسابات", database),
            new StatusComponent("payments", "الدفع بالبطاقة والمحافظ (Paymob)", payments),
        };

        var overall = components.Any(c => c.Status == StatusStates.Outage)
            ? StatusStates.Outage
            : components.Any(c => c.Status == StatusStates.Degraded)
                ? StatusStates.Degraded
                : StatusStates.Operational;

        return new StatusSnapshot(overall, components, DateTime.UtcNow);
    }
}

public static class StatusStates
{
    public const string Operational = "operational";
    public const string Degraded = "degraded";
    public const string Outage = "outage";
}

public sealed record StatusComponent(string Id, string Name, string Status);

public sealed record StatusSnapshot(string Overall, IReadOnlyList<StatusComponent> Components, DateTime CheckedAt);
