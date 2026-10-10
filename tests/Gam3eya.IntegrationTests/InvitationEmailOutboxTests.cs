using FluentAssertions;
using Gam3eya.Application.Features.Invitations.Commands.SendPendingInvitationEmails;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using Gam3eya.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// The invitation-email sender. Hosted services are removed in the test
/// host, so nothing sweeps in the background: each test runs the command
/// itself, once, against rows it created.
/// </summary>
public class InvitationEmailOutboxTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public InvitationEmailOutboxTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<Guid> SeedOutboxRowAsync(InvitationStatus status, DateTime expiresAt)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Gam3eyaDbContext>();

        var group = await db.Groups.AsNoTracking().FirstAsync();
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Email == "member2@gam3eya.demo");

        var invitation = new Invitation
        {
            GroupId = group.Id,
            InvitedUserId = user.Id,
            Token = Guid.NewGuid().ToString("N"),
            ExpiresAt = expiresAt,
            Status = status,
        };
        var row = new InvitationEmailOutbox { Invitation = invitation };

        db.Invitations.Add(invitation);
        db.InvitationEmailOutboxes.Add(row);
        await db.SaveChangesAsync();
        return row.Id;
    }

    private async Task<InvitationEmailOutbox> ReloadAsync(Guid id)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Gam3eyaDbContext>();
        return await db.InvitationEmailOutboxes.AsNoTracking().SingleAsync(o => o.Id == id);
    }

    private async Task RunSweepAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new SendPendingInvitationEmailsCommand());
    }

    [Theory]
    [InlineData(InvitationStatus.Accepted)]
    [InlineData(InvitationStatus.Rejected)]
    [InlineData(InvitationStatus.Cancelled)]
    public async Task An_invitation_that_is_no_longer_pending_is_skipped_not_mailed(InvitationStatus status)
    {
        var id = await SeedOutboxRowAsync(status, DateTime.UtcNow.AddDays(3));

        await RunSweepAsync();

        var row = await ReloadAsync(id);
        row.Status.Should().Be(ExternalMessageStatus.Sent, "it is closed out so it is not retried forever");
        row.SentAt.Should().BeNull("nothing was actually sent");
        row.AttemptCount.Should().Be(0);
        row.LastError.Should().StartWith("skipped");
    }

    [Fact]
    public async Task An_expired_invitation_is_skipped_not_mailed()
    {
        var id = await SeedOutboxRowAsync(InvitationStatus.Pending, DateTime.UtcNow.AddDays(-1));

        await RunSweepAsync();

        var row = await ReloadAsync(id);
        row.Status.Should().Be(ExternalMessageStatus.Sent);
        row.LastError.Should().StartWith("skipped");
    }

    [Fact]
    public async Task A_live_invitation_is_emailed_and_the_row_is_closed()
    {
        var email = _factory.Services.GetRequiredService<FakeEmailService>();
        email.FailWith = null;
        var before = email.Sent.Count;
        var id = await SeedOutboxRowAsync(InvitationStatus.Pending, DateTime.UtcNow.AddDays(3));

        await RunSweepAsync();

        var row = await ReloadAsync(id);
        row.Status.Should().Be(ExternalMessageStatus.Sent);
        row.SentAt.Should().NotBeNull();
        row.AttemptCount.Should().Be(1);
        row.LastError.Should().BeNull();
        email.Sent.Skip(before).Should().Contain(e => e.Kind == "GroupInvitation" && e.To == "member2@gam3eya.demo");
    }

    [Fact]
    public async Task A_send_failure_is_recorded_and_the_row_stays_pending_for_a_retry()
    {
        // Simulated SMTP outage (the fake throws). It must be contained: the sweep does not
        // throw, and the row is retried on a later sweep instead of being lost.
        var email = _factory.Services.GetRequiredService<FakeEmailService>();
        var id = await SeedOutboxRowAsync(InvitationStatus.Pending, DateTime.UtcNow.AddDays(3));

        email.FailWith = new InvalidOperationException("smtp is down");
        try
        {
            var act = async () => await RunSweepAsync();
            await act.Should().NotThrowAsync();
        }
        finally
        {
            email.FailWith = null;
        }

        var row = await ReloadAsync(id);
        row.AttemptCount.Should().Be(1);
        row.Status.Should().Be(ExternalMessageStatus.Pending);
        row.LastError.Should().Contain("smtp is down");
    }
}
