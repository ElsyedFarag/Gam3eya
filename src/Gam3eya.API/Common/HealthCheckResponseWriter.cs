using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Gam3eya.API.Common;

/// <summary>
/// The health check middleware's default response body is just the plain
/// text "Healthy"/"Unhealthy" - enough for a load balancer's TCP-level
/// probe, but not enough to tell someone looking at
/// <c>/health/ready</c> by hand *which* dependency is down. This writes
/// a small JSON body instead, listing every check that ran.
/// </summary>
public static class HealthCheckResponseWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
    };

    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";

        var payload = new
        {
            status = report.Status.ToString(),
            totalDurationMs = report.TotalDuration.TotalMilliseconds,
            checks = report.Entries.Select(entry => new
            {
                name = entry.Key,
                status = entry.Value.Status.ToString(),
                description = entry.Value.Description,
                durationMs = entry.Value.Duration.TotalMilliseconds,
            }),
        };

        return context.Response.WriteAsync(JsonSerializer.Serialize(payload, SerializerOptions));
    }
}
