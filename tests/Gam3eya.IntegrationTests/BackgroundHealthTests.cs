using FluentAssertions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Monitoring.Queries;
using Gam3eya.Contracts.Options;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using Gam3eya.Infrastructure.BackgroundJobs;
using Gam3eya.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// The background-health report against real handlers and an in-memory database. Hosted services are
/// removed in the test host, so nothing drains the queues behind the test's back. Each test seeds its
/// own rows and asserts on its own job/code findings (the factory's database is shared inside the class).
/// </summary>
public class BackgroundHealthTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public BackgroundHealthTests(CustomWebApplicationFactory factory) => _factory = factory;

    private async Task<Guid> UserIdAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Gam3eyaDbContext>();
        return await db.Users.AsNoTracking().Where(u => u.Email == "member1@gam3eya.demo").Select(u => u.Id).SingleAsync();
    }

    /// <summary>SaveChanges stamps CreatedAt = now on insert, so an "old" row is made old with a second save (CreatedAt is not touched on update).</summary>
    private async Task BackdateAsync<T>(Guid id, TimeSpan age) where T : Gam3eya.Domain.Common.BaseAuditableEntity
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Gam3eyaDbContext>();
        var row = await db.Set<T>().SingleAsync(x => x.Id == id);
        row.CreatedAt = DateTime.UtcNow - age;
        await db.SaveChangesAsync();
    }

    private async Task<Gam3eya.Application.Features.Monitoring.Dtos.BackgroundHealthReport> ReportAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new GetBackgroundHealthQuery());
    }

    [Fact]
    public async Task A_message_stuck_in_Pending_is_reported_as_a_backlog()
    {
        var userId = await UserIdAsync();
        Guid id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Gam3eyaDbContext>();
            var message = new ExternalMessage { UserId = userId, Channel = ExternalMessageChannel.Sms, PhoneNumber = "01000000000", Message = "x" };
            db.ExternalMessages.Add(message);
            await db.SaveChangesAsync();
            id = message.Id;
        }

        // Fresh Pending messages are normal traffic, not a problem.
        (await ReportAsync()).Findings.Should().NotContain(f => f.Job == "ExternalMessages" && f.Code == "Backlog");

        await BackdateAsync<ExternalMessage>(id, TimeSpan.FromHours(2));

        var finding = (await ReportAsync()).Findings.Should().ContainSingle(f => f.Job == "ExternalMessages" && f.Code == "Backlog").Which;
        finding.Detail.Should().Contain("Pending").And.NotContain("01000000000", "alerts never carry personal data");
    }

    [Fact]
    public async Task A_message_that_gave_up_recently_is_reported_as_a_failure()
    {
        var userId = await UserIdAsync();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Gam3eyaDbContext>();
            db.PushNotificationOutboxEntries.Add(new PushNotificationOutbox
            {
                UserId = userId, Title = "t", Body = "b", Status = PushNotificationStatus.Failed, AttemptCount = 5,
            });
            await db.SaveChangesAsync();
        }

        (await ReportAsync()).Findings.Should().Contain(f => f.Job == "PushNotifications" && f.Code == "RecentFailures");
    }

    [Fact]
    public async Task A_withdrawal_waiting_for_review_past_the_SLA_is_reported_but_a_fresh_one_is_not()
    {
        var userId = await UserIdAsync();
        Guid fresh, old;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Gam3eyaDbContext>();
            var a = new WalletWithdrawalRequest { UserId = userId, Amount = 10m, Method = WithdrawalMethod.PayPal, Destination = "a@example.com" };
            var b = new WalletWithdrawalRequest { UserId = userId, Amount = 20m, Method = WithdrawalMethod.PayPal, Destination = "b@example.com" };
            db.WalletWithdrawalRequests.AddRange(a, b);
            await db.SaveChangesAsync();
            fresh = a.Id; old = b.Id;
        }

        (await ReportAsync()).Findings.Should().NotContain(f => f.Job == "WalletWithdrawals");

        await BackdateAsync<WalletWithdrawalRequest>(old, TimeSpan.FromHours(30));

        var report = await ReportAsync();
        var finding = report.Findings.Should().ContainSingle(f => f.Job == "WalletWithdrawals" && f.Code == "ReviewOverdue").Which;
        finding.Detail.Should().StartWith("1 withdrawal", "only the old request counts");
        fresh.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task A_job_that_stopped_finishing_sweeps_is_reported_as_stalled()
    {
        var stale = DateTime.UtcNow.AddHours(-3);
        var heartbeats = new StubHeartbeats(
            new JobHeartbeat("HungJob", TimeSpan.FromMinutes(1), TimeSpan.Zero, stale.AddHours(-1), stale),       // last ok 3h ago, expected every 1 min
            new JobHeartbeat("HealthyJob", TimeSpan.FromMinutes(1), TimeSpan.Zero, DateTime.UtcNow.AddMinutes(-10), DateTime.UtcNow.AddSeconds(-20)),
            new JobHeartbeat("NeverRan", TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(10), DateTime.UtcNow.AddHours(-1), null));

        using var scope = _factory.Services.CreateScope();
        var handler = new GetBackgroundHealthQueryHandler(
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            heartbeats,
            scope.ServiceProvider.GetRequiredService<IOptions<BackgroundJobsOptions>>());

        var report = await handler.Handle(new GetBackgroundHealthQuery(), CancellationToken.None);

        report.Findings.Where(f => f.Code == "Stalled").Select(f => f.Job).Should().BeEquivalentTo("HungJob", "NeverRan");
        report.Jobs.Single(j => j.Job == "HealthyJob").Stalled.Should().BeFalse();
    }

    private sealed class StubHeartbeats(params JobHeartbeat[] beats) : IBackgroundJobHeartbeats
    {
        public void Register(string job, TimeSpan interval, TimeSpan initialDelay) { }
        public void Beat(string job) { }
        public IReadOnlyList<JobHeartbeat> Snapshot() => beats;
    }
}
