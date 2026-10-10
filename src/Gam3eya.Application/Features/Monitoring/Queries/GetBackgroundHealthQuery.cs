using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Monitoring.Dtos;
using Gam3eya.Contracts.Options;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Gam3eya.Application.Features.Monitoring.Queries;

/// <summary>
/// One read-only pass over everything that should never sit still. System-triggered by the watchdog
/// and also served to staff (the controller applies the monitoring.view permission) - so, like the
/// other sweep commands, the handler itself has no user guard.
///
/// What counts as a problem is deliberately about THINGS STUCK, not about the volume of work:
///  - a queue (email, WhatsApp/SMS, push) whose oldest Pending row is older than N minutes -> the
///    dispatcher is stuck or the provider is down;
///  - rows that exhausted their retries (Failed) recently -> people are not receiving messages;
///  - wallet withdrawals / InstaPay top-ups waiting for a human longer than the review SLA -> money
///    a member is waiting on (withdrawals and payouts are reviewed by staff here, not auto-sent);
///  - a payout in Failed state;
///  - a background job that has stopped completing sweeps.
/// </summary>
public record GetBackgroundHealthQuery : IRequest<BackgroundHealthReport>;

public class GetBackgroundHealthQueryHandler : IRequestHandler<GetBackgroundHealthQuery, BackgroundHealthReport>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IBackgroundJobHeartbeats _heartbeats;
    private readonly BackgroundJobsOptions.WatchdogSettings _settings;

    public GetBackgroundHealthQueryHandler(
        IUnitOfWork unitOfWork,
        IBackgroundJobHeartbeats heartbeats,
        IOptions<BackgroundJobsOptions> options)
    {
        _unitOfWork = unitOfWork;
        _heartbeats = heartbeats;
        _settings = options.Value.Watchdog;
    }

    public async Task<BackgroundHealthReport> Handle(GetBackgroundHealthQuery request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var backlogCutoff = now.AddMinutes(-_settings.OutboxBacklogMinutes);
        var failedSince = now.AddMinutes(-_settings.FailedLookbackMinutes);
        var findings = new List<BackgroundHealthFinding>();

        // ---- queues ----------------------------------------------------------------------------
        // Each queue is described by two simple projections (no composition after a Select, which
        // EF can't always translate): "created-at of rows stuck in Pending" and "ids of rows that
        // recently gave up".
        var externalMessages = _unitOfWork.Repository<ExternalMessage>().Query();
        await CheckQueueAsync(
            "ExternalMessages",
            externalMessages.Where(m => m.Status == ExternalMessageStatus.Pending && m.CreatedAt < backlogCutoff).Select(m => m.CreatedAt),
            externalMessages.Where(m => m.Status == ExternalMessageStatus.Failed && m.UpdatedAt != null && m.UpdatedAt >= failedSince).Select(m => m.Id),
            now, findings, cancellationToken);

        var invitationEmails = _unitOfWork.Repository<InvitationEmailOutbox>().Query();
        await CheckQueueAsync(
            "InvitationEmails",
            invitationEmails.Where(m => m.Status == ExternalMessageStatus.Pending && m.CreatedAt < backlogCutoff).Select(m => m.CreatedAt),
            invitationEmails.Where(m => m.Status == ExternalMessageStatus.Failed && m.UpdatedAt != null && m.UpdatedAt >= failedSince).Select(m => m.Id),
            now, findings, cancellationToken);

        var pushNotifications = _unitOfWork.Repository<PushNotificationOutbox>().Query();
        await CheckQueueAsync(
            "PushNotifications",
            pushNotifications.Where(m => m.Status == PushNotificationStatus.Pending && m.CreatedAt < backlogCutoff).Select(m => m.CreatedAt),
            pushNotifications.Where(m => m.Status == PushNotificationStatus.Failed && m.UpdatedAt != null && m.UpdatedAt >= failedSince).Select(m => m.Id),
            now, findings, cancellationToken);

        // ---- money waiting on a human -----------------------------------------------------------
        var withdrawalCutoff = now.AddHours(-_settings.WithdrawalReviewHours);
        var staleWithdrawals = _unitOfWork.Repository<WalletWithdrawalRequest>().Query()
            .Where(w => w.Status == WalletWithdrawalStatus.Pending && w.CreatedAt < withdrawalCutoff);
        var withdrawalCount = await staleWithdrawals.CountAsync(cancellationToken);
        if (withdrawalCount > 0)
        {
            var oldest = await staleWithdrawals.MinAsync(w => w.CreatedAt, cancellationToken);
            findings.Add(new BackgroundHealthFinding(
                "WalletWithdrawals", "ReviewOverdue",
                $"{withdrawalCount} withdrawal request(s) waiting for review for more than {_settings.WithdrawalReviewHours}h; oldest {Age(now, oldest)}."));
        }

        var topUpCutoff = now.AddHours(-_settings.TopUpReviewHours);
        var staleTopUps = _unitOfWork.Repository<PaymentGatewayTransaction>().Query()
            .Where(t => t.Status == PaymentGatewayTransactionStatus.UnderReview && t.CreatedAt < topUpCutoff);
        var topUpCount = await staleTopUps.CountAsync(cancellationToken);
        if (topUpCount > 0)
        {
            var oldest = await staleTopUps.MinAsync(t => t.CreatedAt, cancellationToken);
            findings.Add(new BackgroundHealthFinding(
                "WalletTopUps", "ReviewOverdue",
                $"{topUpCount} top-up(s) under review for more than {_settings.TopUpReviewHours}h; oldest {Age(now, oldest)}."));
        }

        var failedPayouts = await _unitOfWork.Repository<Payout>().Query()
            .CountAsync(p => p.Status == PayoutStatus.Failed, cancellationToken);
        if (failedPayouts > 0)
        {
            findings.Add(new BackgroundHealthFinding(
                "Payouts", "Failed",
                $"{failedPayouts} payout(s) are in Failed state and need staff attention."));
        }

        // ---- jobs that stopped ------------------------------------------------------------------
        var jobs = new List<BackgroundJobStatus>();
        foreach (var beat in _heartbeats.Snapshot().OrderBy(b => b.Job))
        {
            // Before its first sweep a job is measured from "registered + initial delay".
            var reference = beat.LastSuccessAtUtc ?? beat.RegisteredAtUtc + beat.InitialDelay;
            var allowed = TimeSpan.FromTicks(beat.Interval.Ticks * Math.Max(1, _settings.StalledJobFactor)) + TimeSpan.FromMinutes(1);
            var stalled = now - reference > allowed;

            jobs.Add(new BackgroundJobStatus(beat.Job, (int)beat.Interval.TotalSeconds, beat.LastSuccessAtUtc, stalled));

            if (stalled)
            {
                findings.Add(new BackgroundHealthFinding(
                    beat.Job, "Stalled",
                    beat.LastSuccessAtUtc is null
                        ? $"has not completed a single sweep since the app started ({Age(now, beat.RegisteredAtUtc)} ago)."
                        : $"last completed a sweep {Age(now, beat.LastSuccessAtUtc.Value)} ago (expected every {(int)beat.Interval.TotalSeconds}s)."));
            }
        }

        return new BackgroundHealthReport(now, findings, jobs);
    }

    private async Task CheckQueueAsync(
        string job,
        IQueryable<DateTime> stuckPendingCreatedAt,
        IQueryable<Guid> recentlyFailedIds,
        DateTime now,
        List<BackgroundHealthFinding> findings,
        CancellationToken cancellationToken)
    {
        var stuckCount = await stuckPendingCreatedAt.CountAsync(cancellationToken);
        if (stuckCount > 0)
        {
            var oldest = await stuckPendingCreatedAt.MinAsync(cancellationToken);
            findings.Add(new BackgroundHealthFinding(
                job, "Backlog",
                $"{stuckCount} item(s) still Pending after more than {_settings.OutboxBacklogMinutes} min; oldest {Age(now, oldest)}."));
        }

        var failedCount = await recentlyFailedIds.CountAsync(cancellationToken);
        if (failedCount > 0)
        {
            findings.Add(new BackgroundHealthFinding(
                job, "RecentFailures",
                $"{failedCount} item(s) gave up after all retries in the last {_settings.FailedLookbackMinutes} min."));
        }
    }

    private static string Age(DateTime now, DateTime then)
    {
        var span = now - then;
        return span.TotalHours >= 48 ? $"{(int)span.TotalDays}d"
            : span.TotalMinutes >= 120 ? $"{(int)span.TotalHours}h"
            : $"{Math.Max(0, (int)span.TotalMinutes)}min";
    }
}
