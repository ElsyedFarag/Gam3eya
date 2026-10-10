using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Installments.Commands.MarkOverdueInstallments;
using Gam3eya.Contracts.Options;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Infrastructure.BackgroundJobs;

/// <summary>
/// Periodically re-evaluates every Pending installment against "now" and
/// flips it to Overdue once its DueDate has passed. Nothing else in the
/// system does this: InstallmentStatusCalculator only runs as a side effect
/// of recording/reversing a Payment, so an installment nobody ever pays
/// would otherwise sit as Pending forever, silently breaking every
/// Overdue-based report and the dashboard's overdue counter.
///
/// Runs once shortly after startup (covers time the app was offline) and
/// then on a fixed interval. Uses IServiceScopeFactory because IMediator /
/// DbContext are scoped services and this host runs for the lifetime of the
/// app, well outside any HTTP request scope.
/// </summary>
public class OverdueInstallmentsBackgroundService : BackgroundService
{
    /// <summary>Name used for the heartbeat and in the "[BackgroundJob:...]" alert marker.</summary>
    private const string JobName = "OverdueInstallments";

    private readonly TimeSpan _interval;
    private readonly TimeSpan _initialDelay;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IBackgroundJobHeartbeats _heartbeats;
    private readonly ILogger<OverdueInstallmentsBackgroundService> _logger;

    public OverdueInstallmentsBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<OverdueInstallmentsBackgroundService> logger,
        IOptions<BackgroundJobsOptions> options,
        IBackgroundJobHeartbeats heartbeats)
    {
        _scopeFactory = scopeFactory;
        _heartbeats = heartbeats;
        _logger = logger;
        _interval = options.Value.OverdueInstallments.Interval;
        _initialDelay = options.Value.OverdueInstallments.InitialDelay;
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

            var updatedCount = await mediator.Send(new MarkOverdueInstallmentsCommand(), stoppingToken);

            if (updatedCount > 0)
            {
                _logger.LogInformation(
                    "Overdue sweep marked {Count} installment(s) as Overdue.",
                    updatedCount);
            }
            // Reached only when the sweep did not throw: proves the job is alive (see watchdog).
            _heartbeats.Beat(JobName);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A failed sweep must never crash the host - it just tries
            // again on the next tick.
            _logger.LogError(ex, "[BackgroundJob:OverdueInstallments] Overdue installments sweep failed.");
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
