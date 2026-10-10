using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Invitations.Commands.SendPendingInvitationEmails;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Gam3eya.Contracts.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Infrastructure.BackgroundJobs;

/// <summary>
/// Drains the InvitationEmailOutbox into real SMTP sends (see
/// SendPendingInvitationEmailsCommand). Short interval because an invitee
/// is waiting on it, but each sweep is capped to a small batch so a bulk
/// import never produces one long burst of outgoing mail.
/// </summary>
public class InvitationEmailDispatcherBackgroundService : BackgroundService
{
    /// <summary>Name used for the heartbeat and in the "[BackgroundJob:...]" alert marker.</summary>
    private const string JobName = "InvitationEmails";

    private readonly TimeSpan _interval;
    private readonly TimeSpan _initialDelay;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IBackgroundJobHeartbeats _heartbeats;
    private readonly ILogger<InvitationEmailDispatcherBackgroundService> _logger;

    public InvitationEmailDispatcherBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<InvitationEmailDispatcherBackgroundService> logger,
        IOptions<BackgroundJobsOptions> options,
        IBackgroundJobHeartbeats heartbeats)
    {
        _scopeFactory = scopeFactory;
        _heartbeats = heartbeats;
        _logger = logger;
        _interval = options.Value.InvitationEmailDispatcher.Interval;
        _initialDelay = options.Value.InvitationEmailDispatcher.InitialDelay;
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

            var sentCount = await mediator.Send(new SendPendingInvitationEmailsCommand(), stoppingToken);

            if (sentCount > 0)
            {
                _logger.LogInformation("Invitation email sweep sent {Count} email(s).", sentCount);
            }
            // Reached only when the sweep did not throw: proves the job is alive (see watchdog).
            _heartbeats.Beat(JobName);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A failed sweep must never crash the host - queued messages
            // simply wait for the next tick.
            _logger.LogError(ex, "[BackgroundJob:InvitationEmails] Invitation email dispatch sweep failed.");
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
