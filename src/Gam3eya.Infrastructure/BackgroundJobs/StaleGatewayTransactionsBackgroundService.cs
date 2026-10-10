using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Payments.Commands.ExpireStalePaymentGatewayTransactions;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Gam3eya.Contracts.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Infrastructure.BackgroundJobs;

/// <summary>
/// Periodically marks PaymentGatewayTransaction rows Failed once they've
/// sat Pending for over an hour with no webhook ever arriving - see
/// ExpireStalePaymentGatewayTransactionsCommand for why this exists and
/// HandlePaymobWebhookCommand's reconciliation-logging branch for the
/// safety net if a genuine success webhook still shows up late.
///
/// Runs once every 30 minutes - frequent enough that "abandoned an hour
/// ago" gets cleaned up reasonably promptly for reporting purposes,
/// without needing anywhere near the urgency of the overdue-installments
/// or notification sweeps.
/// </summary>
public class StaleGatewayTransactionsBackgroundService : BackgroundService
{
    /// <summary>Name used for the heartbeat and in the "[BackgroundJob:...]" alert marker.</summary>
    private const string JobName = "StaleGatewayTransactions";

    private readonly TimeSpan _interval;
    private readonly TimeSpan _initialDelay;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IBackgroundJobHeartbeats _heartbeats;
    private readonly ILogger<StaleGatewayTransactionsBackgroundService> _logger;

    public StaleGatewayTransactionsBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<StaleGatewayTransactionsBackgroundService> logger,
        IOptions<BackgroundJobsOptions> options,
        IBackgroundJobHeartbeats heartbeats)
    {
        _scopeFactory = scopeFactory;
        _heartbeats = heartbeats;
        _logger = logger;
        _interval = options.Value.StaleGatewayTransactions.Interval;
        _initialDelay = options.Value.StaleGatewayTransactions.InitialDelay;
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
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

            var expiredCount = await mediator.Send(
                new ExpireStalePaymentGatewayTransactionsCommand(), stoppingToken);

            if (expiredCount > 0)
            {
                _logger.LogInformation(
                    "Stale gateway transaction sweep expired {Count} abandoned checkout attempt(s).",
                    expiredCount);
            }
            // Reached only when the sweep did not throw: proves the job is alive (see watchdog).
            _heartbeats.Beat(JobName);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A failed sweep must never crash the host - it just tries
            // again on the next tick.
            _logger.LogError(ex, "[BackgroundJob:StaleGatewayTransactions] Stale gateway transaction sweep failed.");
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
