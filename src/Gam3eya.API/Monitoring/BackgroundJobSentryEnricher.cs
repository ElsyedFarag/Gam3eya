using Gam3eya.Application.Common.Monitoring;
using Sentry;

namespace Gam3eya.API.Monitoring;

/// <summary>
/// Runs inside Sentry's BeforeSend (Program.cs) for every event. For events raised by background-job
/// alerts - recognised by the "[BackgroundJob:Job][Code]" marker - it:
///  - tags them (alert.kind=background-job, background.job=Job, background.code=Code) so dashboards
///    and tag-based alert rules can filter on them, and
///  - sets a fingerprint of (job, code) so ONE problem is ONE Sentry issue and two different problems
///    never merge into a single issue (Sentry otherwise groups all log messages by template, and the
///    watchdog uses one template for every finding - merged issues would hide a second problem
///    behind the alert throttle of the first).
/// Events without the marker are returned untouched. Sweep exceptions keep Sentry's own stack-trace
/// grouping; only the code-carrying alerts get a custom fingerprint.
/// </summary>
public static class BackgroundJobSentryEnricher
{
    public const string KindTag = "alert.kind";
    public const string KindValue = "background-job";

    public static SentryEvent Enrich(SentryEvent sentryEvent)
    {
        // Formatted = the rendered text with real values; Message = the template. The marker is at the
        // start of both, but only the rendered text has the actual job/code names to parse.
        var text = sentryEvent.Message?.Formatted ?? sentryEvent.Message?.Message;
        if (!BackgroundJobAlerts.TryParse(text, out var job, out var code))
        {
            return sentryEvent;
        }

        sentryEvent.SetTag(KindTag, KindValue);
        sentryEvent.SetTag("background.job", job);

        if (code is not null)
        {
            sentryEvent.SetTag("background.code", code);
            sentryEvent.SetFingerprint(new[] { KindValue, job, code });
        }

        return sentryEvent;
    }
}
