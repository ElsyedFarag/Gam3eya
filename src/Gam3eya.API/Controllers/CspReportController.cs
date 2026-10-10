using Gam3eya.API.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Gam3eya.API.Controllers;

/// <summary>
/// Receives Content-Security-Policy violation reports sent by browsers via
/// the <c>report-uri</c> directive set on the frontend's nginx. Anonymous by
/// necessity (browsers send these without credentials), so it is rate
/// limited, reads a hard-capped body, and only ever logs - nothing from the
/// payload is stored or echoed back.
/// </summary>
[Route("api/csp-report")]
[AllowAnonymous]
[EnableRateLimiting(RateLimiting.AuthPolicy)]
public class CspReportController : ApiControllerBase
{
    private const int MaxBodyBytes = 8 * 1024;

    private readonly ILogger<CspReportController> _logger;

    public CspReportController(ILogger<CspReportController> logger)
    {
        _logger = logger;
    }

    [HttpPost]
    [Consumes("application/csp-report", "application/reports+json", "application/json")]
    public async Task<IActionResult> Report(CancellationToken cancellationToken)
    {
        if (Request.ContentLength is > MaxBodyBytes)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var buffer = new char[MaxBodyBytes];
        using var reader = new StreamReader(Request.Body);
        var read = await reader.ReadBlockAsync(buffer, 0, buffer.Length);

        // Structured log so the monitoring phase (Sentry/App Insights) can
        // alert on a spike; the raw report is attacker-controlled text, so
        // it is logged as a single value, never interpolated into the
        // message template.
        _logger.LogWarning(
            "[CSP] Violation report received. Report={Report}",
            new string(buffer, 0, read));

        return NoContent();
    }
}
