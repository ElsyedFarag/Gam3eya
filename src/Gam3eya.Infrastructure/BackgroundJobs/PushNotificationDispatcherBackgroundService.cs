using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Notifications.Commands.SendPendingPushNotifications;
using Gam3eya.Contracts.Options;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Infrastructure.BackgroundJobs;

/// <summary>
/// Same shape as ExternalMessageDispatcherBackgroundService - a plain
/// polling loop rather than a message queue/Hangfire, consistent with
/// every other background job in this project (see that class's own doc
/// comment for the reasoning). 30s is a deliberately short interval:
/// unlike WhatsApp/SMS reminders (which are useful even a few minutes
/// late), a push notification's whole value is showing up while it's
/// still relevant to whatever the user is doing.
/// </summary>
public class PushNotificationDispatcherBackgroundService : BackgroundService
{
    /// <summary>Name used for the heartbeat and in the "[BackgroundJob:...]" alert marker.</summary>
    private const string JobName = "PushNotifications";

    private readonly TimeSpan _interval;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IBackgroundJobHeartbeats _heartbeats;
    private readonly ILogger<PushNotificationDispatcherBackgroundService> _logger;

    public PushNotificationDispatcherBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<PushNotificationDispatcherBackgroundService> logger,
        IOptions<BackgroundJobsOptions> options,
        IBackgroundJobHeartbeats heartbeats)
    {
        _scopeFactory = scopeFactory;
        _heartbeats = heartbeats;
        _logger = logger;
        _interval = options.Value.PushNotificationDispatcher.Interval;
        _heartbeats.Register(JobName, _interval, TimeSpan.Zero);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

                var sentCount = await mediator.Send(new SendPendingPushNotificationsCommand(), stoppingToken);

                if (sentCount > 0)
                {
                    _logger.LogInformation("Delivered {SentCount} pending push notification(s).", sentCount);
                }
                // Reached only when the sweep did not throw: proves the job is alive (see watchdog).
                _heartbeats.Beat(JobName);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A bad sweep should never kill the loop - the next
                // iteration just tries again, same as every other
                // background service in this project.
                _logger.LogError(ex, "[BackgroundJob:PushNotifications] Push notification dispatch sweep failed.");
            }

            try
            {
                await Task.Delay(_interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
