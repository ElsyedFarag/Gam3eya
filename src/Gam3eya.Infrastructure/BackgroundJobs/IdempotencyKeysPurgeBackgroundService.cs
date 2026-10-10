using Gam3eya.Application.Common.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Gam3eya.Contracts.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Infrastructure.BackgroundJobs;

/// <summary>
/// Periodically deletes IdempotencyKey rows past their ExpiresAt.
/// IdempotencyService.TryStartAsync already treats an expired key as
/// reusable on its own (see the Revive path), so nothing about correctness
/// depends on this running - it exists purely so the table doesn't grow
/// forever, since one row is written per successful state-changing
/// request (payments, payouts, member actions, ...) and most Idempotency
/// keys are never touched again after their 24-hour window closes.
///
/// Runs infrequently (once every 6 hours) since this is pure housekeeping
/// with no time-sensitivity, unlike the notification sweeps.
/// </summary>
public class IdempotencyKeysPurgeBackgroundService : BackgroundService
{
    /// <summary>Name used for the heartbeat and in the "[BackgroundJob:...]" alert marker.</summary>
    private const string JobName = "IdempotencyKeysPurge";

    private readonly TimeSpan _interval;
    private readonly TimeSpan _initialDelay;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IBackgroundJobHeartbeats _heartbeats;
    private readonly ILogger<IdempotencyKeysPurgeBackgroundService> _logger;

    public IdempotencyKeysPurgeBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<IdempotencyKeysPurgeBackgroundService> logger,
        IOptions<BackgroundJobsOptions> options,
        IBackgroundJobHeartbeats heartbeats)
    {
        _scopeFactory = scopeFactory;
        _heartbeats = heartbeats;
        _logger = logger;
        _interval = options.Value.IdempotencyKeysPurge.Interval;
        _initialDelay = options.Value.IdempotencyKeysPurge.InitialDelay;
        _heartbeats.Register(JobName, _interval, _initialDelay);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(_initialDelay, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(_interval);

        do
        {
            await RunOnceAsync(stoppingToken);
        }
        while (!stoppingToken.IsCancellationRequested
               && await WaitForNextTickAsync(timer, stoppingToken));
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var idempotencyService = scope.ServiceProvider.GetRequiredService<IIdempotencyService>();

            var deletedCount = await idempotencyService.PurgeExpiredAsync(stoppingToken);

            if (deletedCount > 0)
            {
                _logger.LogInformation(
                    "Idempotency-key purge removed {Count} expired record(s).",
                    deletedCount);
            }
            // Reached only when the sweep did not throw: proves the job is alive (see watchdog).
            _heartbeats.Beat(JobName);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A failed sweep must never crash the host - expired rows
            // just accumulate a little longer until the next tick.
            _logger.LogError(ex, "[BackgroundJob:IdempotencyKeysPurge] Idempotency-key purge sweep failed.");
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
