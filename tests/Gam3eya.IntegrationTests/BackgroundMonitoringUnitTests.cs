using FluentAssertions;
using Gam3eya.API.Monitoring;
using Gam3eya.Application.Common.Monitoring;
using Gam3eya.Infrastructure.BackgroundJobs;
using Sentry;
using Xunit;

namespace Gam3eya.IntegrationTests;

public class BackgroundJobAlertsTests
{
    [Theory]
    [InlineData("[BackgroundJob:ExternalMessages][Backlog] 12 pending", "ExternalMessages", "Backlog")]
    [InlineData("[BackgroundJob:Test][TestAlert] Manual test", "Test", "TestAlert")]
    [InlineData("[BackgroundJob:OverdueInstallments] Overdue installments sweep failed.", "OverdueInstallments", null)]
    [InlineData("[BackgroundJob:Payouts][Failed]", "Payouts", "Failed")]
    public void Marker_messages_are_parsed_into_job_and_code(string message, string job, string? code)
    {
        BackgroundJobAlerts.TryParse(message, out var parsedJob, out var parsedCode).Should().BeTrue();
        parsedJob.Should().Be(job);
        parsedCode.Should().Be(code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Some other error")]
    [InlineData("prefix [BackgroundJob:X] not at the start")]
    [InlineData("[BackgroundJob:")]
    [InlineData("[BackgroundJob:]")]
    public void Anything_else_is_not_an_alert(string? message)
    {
        BackgroundJobAlerts.TryParse(message, out _, out _).Should().BeFalse();
    }
}

public class BackgroundJobSentryEnricherTests
{
    private static SentryEvent EventWith(string formatted) =>
        new() { Message = new SentryMessage { Formatted = formatted, Message = "[BackgroundJob:{Job}][{Code}] {Detail}" } };

    [Fact]
    public void A_watchdog_finding_is_tagged_and_fingerprinted_by_job_and_code()
    {
        var evt = BackgroundJobSentryEnricher.Enrich(EventWith("[BackgroundJob:ExternalMessages][Backlog] 3 item(s) pending"));

        evt.Tags["alert.kind"].Should().Be("background-job");
        evt.Tags["background.job"].Should().Be("ExternalMessages");
        evt.Tags["background.code"].Should().Be("Backlog");
        evt.Fingerprint.Should().Equal("background-job", "ExternalMessages", "Backlog");
    }

    [Fact]
    public void Two_different_problems_never_share_a_fingerprint()
    {
        var a = BackgroundJobSentryEnricher.Enrich(EventWith("[BackgroundJob:ExternalMessages][Backlog] x"));
        var b = BackgroundJobSentryEnricher.Enrich(EventWith("[BackgroundJob:ExternalMessages][RecentFailures] x"));
        var c = BackgroundJobSentryEnricher.Enrich(EventWith("[BackgroundJob:InvitationEmails][Backlog] x"));

        new[] { a.Fingerprint, b.Fingerprint, c.Fingerprint }
            .Select(f => string.Join("/", f))
            .Distinct().Should().HaveCount(3);
    }

    [Fact]
    public void A_sweep_exception_is_tagged_but_keeps_sentrys_own_grouping()
    {
        var evt = BackgroundJobSentryEnricher.Enrich(EventWith("[BackgroundJob:OverdueInstallments] Overdue installments sweep failed."));

        evt.Tags["alert.kind"].Should().Be("background-job");
        evt.Tags["background.job"].Should().Be("OverdueInstallments");
        evt.Tags.Should().NotContainKey("background.code");
        evt.Fingerprint.Should().BeNullOrEmpty();
    }

    [Fact]
    public void Ordinary_events_are_left_alone()
    {
        var evt = BackgroundJobSentryEnricher.Enrich(EventWith("Unhandled exception in GET /api/v1/groups"));

        evt.Tags.Should().NotContainKey("alert.kind");
        evt.Fingerprint.Should().BeNullOrEmpty();
    }

    [Fact]
    public void An_event_with_no_message_does_not_throw()
    {
        var act = () => BackgroundJobSentryEnricher.Enrich(new SentryEvent());
        act.Should().NotThrow();
    }
}

public class AlertCooldownTrackerTests
{
    private static readonly DateTime T0 = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_new_problem_alerts_once_then_stays_quiet_within_the_cooldown()
    {
        var tracker = new AlertCooldownTracker(TimeSpan.FromHours(6));

        tracker.Evaluate(["a"], T0).Should().Equal("a");
        tracker.Evaluate(["a"], T0.AddMinutes(5)).Should().BeEmpty();
        tracker.Evaluate(["a"], T0.AddHours(5)).Should().BeEmpty();
    }

    [Fact]
    public void A_problem_that_persists_past_the_cooldown_reminds()
    {
        var tracker = new AlertCooldownTracker(TimeSpan.FromHours(6));

        tracker.Evaluate(["a"], T0);
        tracker.Evaluate(["a"], T0.AddHours(6)).Should().Equal("a");
        tracker.Evaluate(["a"], T0.AddHours(7)).Should().BeEmpty("the reminder restarted the cooldown");
    }

    [Fact]
    public void A_problem_that_was_fixed_and_comes_back_alerts_immediately()
    {
        var tracker = new AlertCooldownTracker(TimeSpan.FromHours(6));

        tracker.Evaluate(["a"], T0).Should().Equal("a");
        tracker.Evaluate([], T0.AddMinutes(5)).Should().BeEmpty();           // fixed
        tracker.Evaluate(["a"], T0.AddMinutes(10)).Should().Equal("a");      // recurred: news again
    }

    [Fact]
    public void Problems_are_tracked_independently()
    {
        var tracker = new AlertCooldownTracker(TimeSpan.FromHours(6));

        tracker.Evaluate(["a"], T0).Should().Equal("a");
        tracker.Evaluate(["a", "b"], T0.AddMinutes(5)).Should().Equal("b");
    }
}
