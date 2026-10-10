using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Subscriptions.Commands.SendSubscriptionExpiryReminders;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Gam3eya.Contracts.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Infrastructure.BackgroundJobs;

/// <summary>
/// Periodically reminds users a few days before their paid subscription's
/// CurrentPeriodEnd (manual-renewal model - nothing auto-charges, so this
/// is the only thing standing between a paying user and an unexpected
/// downgrade), and downgrades any subscription whose period has actually
/// ended back to the default (free) plan. Same scope/schedule shape as
/// InstallmentDueNotificationsBackgroundService - IMediator/DbContext are
/// scoped services, and this host outlives any single HTTP request.
/// </summary>
public class SubscriptionExpiryBackgroundService : BackgroundService
{
    /// <summary>Name used for the heartbeat and in the "[BackgroundJob:...]" alert marker.</summary>
    private const string JobName = "SubscriptionExpiry";

    private readonly TimeSpan _interval;
    private readonly TimeSpan _initialDelay;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IBackgroundJobHeartbeats _heartbeats;
    private readonly ILogger<SubscriptionExpiryBackgroundService> _logger;

    public SubscriptionExpiryBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<SubscriptionExpiryBackgroundService> logger,
        IOptions<BackgroundJobsOptions> options,
        IBackgroundJobHeartbeats heartbeats)
    {
        _scopeFactory = scopeFactory;
        _heartbeats = heartbeats;
        _logger = logger;
        _interval = options.Value.SubscriptionExpiry.Interval;
        _initialDelay = options.Value.SubscriptionExpiry.InitialDelay;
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

            var result = await mediator.Send(new SendSubscriptionExpiryRemindersCommand(), stoppingToken);

            if (result.RemindersSent > 0 || result.Downgraded > 0)
            {
                _logger.LogInformation(
                    "Subscription expiry sweep sent {Reminders} reminder(s) and downgraded {Downgraded} lapsed subscription(s).",
                    result.RemindersSent,
                    result.Downgraded);
            }
            // Reached only when the sweep did not throw: proves the job is alive (see watchdog).
            _heartbeats.Beat(JobName);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A failed sweep must never crash the host - it just tries
            // again on the next tick.
            _logger.LogError(ex, "[BackgroundJob:SubscriptionExpiry] Subscription expiry sweep failed.");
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
