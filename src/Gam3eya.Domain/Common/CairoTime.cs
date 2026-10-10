namespace Gam3eya.Domain.Common;

/// <summary>
/// Everything in this codebase stores instants as UTC (DateTime.UtcNow) -
/// correctly. But a due *date* (Installment.DueDate, GroupCycle.DueDate) is
/// conceptually a calendar day a member owes money by, chosen by whoever
/// set up the group's schedule while thinking in Cairo's calendar, not a
/// precise UTC instant. Comparing that date directly against
/// DateTime.UtcNow (as InstallmentStatusCalculator and
/// MarkOverdueInstallmentsCommand both used to) means an installment due
/// "2026-01-15" starts being treated as overdue at 2026-01-15T00:00:00Z -
/// which is already 2026-01-15 02:00 (or 03:00 in Cairo's summer/DST-like
/// offset historically, though Egypt has not observed DST since 2015) in
/// Cairo, i.e. still the morning of the due day itself, hours before a
/// member in Cairo would consider that day to be over.
///
/// This gives the full calendar day (in Cairo) to pay before anything is
/// considered late, matching what "due on this date" means to the person
/// who set the date.
/// </summary>
public static class CairoTime
{
    private static readonly TimeZoneInfo Zone = ResolveZone();

    private static TimeZoneInfo ResolveZone()
    {
        // The IANA id ("Africa/Cairo") resolves on Linux/macOS (and on
        // .NET's ICU-backed TimeZoneInfo on modern Windows); the legacy
        // Windows id is kept as a fallback for older or non-ICU Windows
        // hosts, which is what runasp.net (this app's target host) runs.
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time");
        }
    }

    /// <summary>
    /// Today's calendar date in Cairo (a plain, time-of-day-free
    /// <see cref="DateTime"/> with <see cref="DateTimeKind.Unspecified"/>,
    /// matching how DueDate columns are stored) as of the given UTC
    /// instant.
    /// </summary>
    public static DateTime TodayInCairo(DateTime utcNow)
    {
        var utc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        var cairoNow = TimeZoneInfo.ConvertTimeFromUtc(utc, Zone);
        return cairoNow.Date;
    }

    /// <summary>
    /// True once Cairo's current calendar date has moved past
    /// <paramref name="dueDate"/>'s calendar date - i.e. the due day (all
    /// of it, in Cairo) has fully elapsed as of <paramref name="utcNow"/>.
    /// </summary>
    public static bool HasCairoDayElapsed(DateTime dueDate, DateTime utcNow) =>
        dueDate.Date < TodayInCairo(utcNow);

    /// <summary>
    /// Converts a UTC instant to Cairo local time, for anything printed
    /// into a static, already-generated artifact (a PDF/Excel report, a
    /// receipt) where there is no "viewer's own device" to defer to the
    /// way a live web page can (see frontend/src/lib/utils.ts's
    /// formatDate/formatDateTime, which use the browser's local timezone
    /// instead of this for exactly that reason) - a file generated once
    /// on the server has to pick some fixed timezone, and Cairo is the
    /// only one that means anything for this app.
    /// </summary>
    public static DateTime ToCairoLocalTime(DateTime utcInstant) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcInstant, DateTimeKind.Utc), Zone);
}
