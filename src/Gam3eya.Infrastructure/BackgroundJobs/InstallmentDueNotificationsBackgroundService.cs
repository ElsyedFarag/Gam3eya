using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Installments.Commands.SendInstallmentDueNotifications;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Gam3eya.Contracts.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Infrastructure.BackgroundJobs;

/// <summary>
/// Periodically notifies each member both a few days before an installment's
/// DueDate and again the moment it's actually due, so nobody has to
/// remember to check the app. Runs on its own schedule/scope for the same
/// reason as <see cref="OverdueInstallmentsBackgroundService"/>: IMediator /
/// DbContext are scoped services, and this host outlives any single HTTP
/// request.
/// </summary>
public class InstallmentDueNotificationsBackgroundService : BackgroundService
{
    /// <summary>Name used for the heartbeat and in the "[BackgroundJob:...]" alert marker.</summary>
    private const string JobName = "InstallmentDueNotifications";

    private readonly TimeSpan _interval;
    private readonly TimeSpan _initialDelay;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IBackgroundJobHeartbeats _heartbeats;
    private readonly ILogger<InstallmentDueNotificationsBackgroundService> _logger;

    public InstallmentDueNotificationsBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<InstallmentDueNotificationsBackgroundService> logger,
        IOptions<BackgroundJobsOptions> options,
        IBackgroundJobHeartbeats heartbeats)
    {
        _scopeFactory = scopeFactory;
        _heartbeats = heartbeats;
        _logger = logger;
        _interval = options.Value.InstallmentDueNotifications.Interval;
        _initialDelay = options.Value.InstallmentDueNotifications.InitialDelay;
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

            var result = await mediator.Send(new SendInstallmentDueNotificationsCommand(), stoppingToken);

            if (result.RemindersSent > 0 || result.DueNotificationsSent > 0)
            {
                _logger.LogInformation(
                    "Installment notification sweep sent {Reminders} reminder(s) and {DueNotices} due-date notice(s).",
                    result.RemindersSent,
                    result.DueNotificationsSent);
            }
            // Reached only when the sweep did not throw: proves the job is alive (see watchdog).
            _heartbeats.Beat(JobName);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A failed sweep must never crash the host - it just tries
            // again on the next tick.
            _logger.LogError(ex, "[BackgroundJob:InstallmentDueNotifications] Installment due-notifications sweep failed.");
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
