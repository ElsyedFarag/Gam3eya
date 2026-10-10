using FluentAssertions;
using Gam3eya.Application.Features.FeatureFlags.Common;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>Pure logic - no web host needed, so these run in milliseconds.</summary>
public class FeatureFlagEvaluatorTests
{
    private static FeatureFlagRule Rule(bool enabled = true, int pct = 100, bool adminsOnly = false) =>
        new("test-flag", enabled, pct, adminsOnly);

    [Fact]
    public void A_disabled_flag_is_off_for_everyone_including_admins_at_100_percent()
    {
        FeatureFlagEvaluator.IsEnabledFor(Rule(enabled: false, pct: 100), Guid.NewGuid(), isAdmin: true)
            .Should().BeFalse();
    }

    [Fact]
    public void Full_rollout_is_on_even_for_anonymous_callers()
    {
        FeatureFlagEvaluator.IsEnabledFor(Rule(pct: 100), userId: null, isAdmin: false).Should().BeTrue();
    }

    [Fact]
    public void Zero_percent_is_off_for_everyone()
    {
        FeatureFlagEvaluator.IsEnabledFor(Rule(pct: 0), Guid.NewGuid(), isAdmin: true).Should().BeFalse();
    }

    [Fact]
    public void A_partial_rollout_is_off_for_anonymous_callers()
    {
        FeatureFlagEvaluator.IsEnabledFor(Rule(pct: 50), userId: null, isAdmin: false).Should().BeFalse();
    }

    [Fact]
    public void Admins_only_ignores_the_percentage()
    {
        var rule = Rule(pct: 0, adminsOnly: true);

        FeatureFlagEvaluator.IsEnabledFor(rule, Guid.NewGuid(), isAdmin: true).Should().BeTrue();
        FeatureFlagEvaluator.IsEnabledFor(rule, Guid.NewGuid(), isAdmin: false).Should().BeFalse();
    }

    [Fact]
    public void The_same_user_always_gets_the_same_answer()
    {
        var user = Guid.NewGuid();
        var first = FeatureFlagEvaluator.IsEnabledFor(Rule(pct: 37), user, false);

        for (var i = 0; i < 20; i++)
        {
            FeatureFlagEvaluator.IsEnabledFor(Rule(pct: 37), user, false).Should().Be(first);
        }
    }

    [Fact]
    public void Raising_the_percentage_only_adds_users_never_removes_them()
    {
        var users = Enumerable.Range(0, 500).Select(_ => Guid.NewGuid()).ToList();

        var at20 = users.Where(u => FeatureFlagEvaluator.IsEnabledFor(Rule(pct: 20), u, false)).ToHashSet();
        var at60 = users.Where(u => FeatureFlagEvaluator.IsEnabledFor(Rule(pct: 60), u, false)).ToHashSet();

        at20.IsSubsetOf(at60).Should().BeTrue();
    }

    [Fact]
    public void A_50_percent_rollout_lands_roughly_half_the_users()
    {
        var users = Enumerable.Range(0, 4000).Select(_ => Guid.NewGuid());

        var on = users.Count(u => FeatureFlagEvaluator.IsEnabledFor(Rule(pct: 50), u, false));

        on.Should().BeInRange(1700, 2300);
    }

    [Fact]
    public void Different_flags_bucket_the_same_user_independently()
    {
        var users = Enumerable.Range(0, 400).Select(_ => Guid.NewGuid()).ToList();

        var differing = users.Count(u =>
            FeatureFlagEvaluator.Bucket("flag-a", u) != FeatureFlagEvaluator.Bucket("flag-b", u));

        differing.Should().BeGreaterThan(300);
    }
}
