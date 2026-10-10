using Gam3eya.Application.Common.Monitoring;
using Gam3eya.Application.Features.Monitoring.Queries;
using Gam3eya.Contracts.Options;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Infrastructure.BackgroundJobs;

/// <summary>
/// The "is anything quietly stuck?" check, every few minutes. It runs the same
/// GetBackgroundHealthQuery the admin API serves and turns every finding into ONE
/// Error log line starting with the BackgroundJob marker - Serilog's Sentry sink ships
/// Error events, and the Sentry alert rule in ops/sentry/alert-rules.json emails on that marker.
///
/// Repeats are throttled by <see cref="AlertCooldownTracker"/>. This service only READS and
/// logs; it never retries, resends or "fixes" anything - the dispatchers own that.
/// Its own failure is logged too, so a broken watchdog is also visible.
/// </summary>
public class BackgroundHealthWatchdogBackgroundService : BackgroundService
{
    public const string JobName = "Watchdog";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BackgroundHealthWatchdogBackgroundService> _logger;
    private readonly BackgroundJobsOptions.WatchdogSettings _settings;
    private readonly AlertCooldownTracker _cooldown;

    public BackgroundHealthWatchdogBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<BackgroundHealthWatchdogBackgroundService> logger,
        IOptions<BackgroundJobsOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _settings = options.Value.Watchdog;
        _cooldown = new AlertCooldownTracker(_settings.AlertCooldown);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(_settings.InitialDelay, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(_settings.Interval);

        do
        {
            await RunOnceAsync(stoppingToken);
        }
        while (!stoppingToken.IsCancellationRequested && await WaitForNextTickAsync(timer, stoppingToken));
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var report = await scope.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new GetBackgroundHealthQuery(), stoppingToken);

            var byKey = report.Findings.ToDictionary(f => $"{f.Job}/{f.Code}");
            foreach (var key in _cooldown.Evaluate(byKey.Keys, DateTime.UtcNow))
            {
                var finding = byKey[key];

                // Marker format: "[BackgroundJob:<Job>][<Code>] <detail>" - see BackgroundJobAlerts.
                // Job/Code are fixed vocabulary, Detail carries counts and ages only (no personal data).
                _logger.LogError(
                    BackgroundJobAlerts.Marker + "{Job}][{Code}] {Detail}",
                    finding.Job, finding.Code, finding.Detail);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, BackgroundJobAlerts.Marker + JobName + "] health check itself failed.");
        }
    }

    private static async Task<bool> WaitForNextTickAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
