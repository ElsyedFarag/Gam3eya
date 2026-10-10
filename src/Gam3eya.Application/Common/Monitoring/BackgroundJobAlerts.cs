namespace Gam3eya.Application.Common.Monitoring;

/// <summary>
/// Every log line that should page someone about a background job starts with this marker:
///   "[BackgroundJob:ExternalMessages][Backlog] 12 pending, oldest 42 min"
/// The marker is what the Sentry alert rule matches on (ops/sentry/alert-rules.json) and what
/// the Sentry BeforeSend hook uses to tag and group the event (Gam3eya.API/Monitoring).
/// Keep the format: job name, then an optional condition code, both in square brackets.
/// </summary>
public static class BackgroundJobAlerts
{
    public const string Marker = "[BackgroundJob:";

    /// <summary>Splits "[BackgroundJob:Job][Code] text" into (Job, Code). Code is null for plain sweep failures.</summary>
    public static bool TryParse(string? message, out string job, out string? code)
    {
        job = string.Empty;
        code = null;

        if (message is null || !message.StartsWith(Marker, StringComparison.Ordinal))
        {
            return false;
        }

        var jobEnd = message.IndexOf(']', Marker.Length);
        if (jobEnd <= Marker.Length)
        {
            return false;
        }

        job = message[Marker.Length..jobEnd];

        // Optional second bracket group immediately after the first.
        var rest = message.AsSpan(jobEnd + 1);
        if (rest.Length > 1 && rest[0] == '[')
        {
            var codeEnd = rest.IndexOf(']');
            if (codeEnd > 1)
            {
                code = rest[1..codeEnd].ToString();
            }
        }

        return true;
    }
}
