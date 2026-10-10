using FluentAssertions;
using Gam3eya.Domain.Common;
using Xunit;

namespace Gam3eya.PaymobTests;

public class CairoTimeTests
{
    // Egypt has not observed DST since 2015 - a fixed UTC+2 offset applies
    // year-round, so these fixed offsets are safe across all seasons.

    [Fact]
    public void An_installment_due_today_in_Cairo_is_not_yet_overdue()
    {
        // 2026-01-15 09:00 UTC = 2026-01-15 11:00 Cairo - still the due day itself.
        var utcNow = new DateTime(2026, 1, 15, 9, 0, 0, DateTimeKind.Utc);
        var dueDate = new DateTime(2026, 1, 15);

        CairoTime.HasCairoDayElapsed(dueDate, utcNow).Should().BeFalse();
    }

    [Fact]
    public void An_installment_is_not_overdue_just_after_UTC_midnight_on_its_due_date()
    {
        // This is exactly the bug being fixed: 00:30 UTC on the due date
        // itself is already 02:30 Cairo time - still the due day, not the
        // day after it, so this must NOT be treated as overdue.
        var utcNow = new DateTime(2026, 1, 15, 0, 30, 0, DateTimeKind.Utc);
        var dueDate = new DateTime(2026, 1, 15);

        CairoTime.HasCairoDayElapsed(dueDate, utcNow).Should().BeFalse();
    }

    [Fact]
    public void An_installment_becomes_overdue_once_the_Cairo_calendar_day_has_moved_on()
    {
        // 2026-01-15 22:30 UTC = 2026-01-16 00:30 Cairo - Cairo has already
        // moved into the next calendar day, so the due day is over.
        var utcNow = new DateTime(2026, 1, 15, 22, 30, 0, DateTimeKind.Utc);
        var dueDate = new DateTime(2026, 1, 15);

        CairoTime.HasCairoDayElapsed(dueDate, utcNow).Should().BeTrue();
    }

    [Fact]
    public void An_installment_due_in_the_future_is_never_overdue()
    {
        var utcNow = new DateTime(2026, 1, 15, 23, 59, 0, DateTimeKind.Utc);
        var dueDate = new DateTime(2026, 1, 20);

        CairoTime.HasCairoDayElapsed(dueDate, utcNow).Should().BeFalse();
    }

    [Fact]
    public void TodayInCairo_rolls_over_two_hours_before_UTC_midnight()
    {
        // 2026-06-30 22:00 UTC = 2026-07-01 00:00 Cairo.
        var utcNow = new DateTime(2026, 6, 30, 22, 0, 0, DateTimeKind.Utc);

        CairoTime.TodayInCairo(utcNow).Should().Be(new DateTime(2026, 7, 1));
    }
}
