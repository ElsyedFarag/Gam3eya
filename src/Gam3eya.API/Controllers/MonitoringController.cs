using Gam3eya.API.Common;
using Gam3eya.Application.Features.Monitoring.Commands;
using Gam3eya.Application.Features.Monitoring.Dtos;
using Gam3eya.Application.Features.Monitoring.Queries;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers;

/// <summary>Operational health for staff: what is stuck right now, and a way to test alerting.</summary>
[Route("api/admin/monitoring")]
[Authorize(Policy = Permissions.Staff)]
public class MonitoringController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public MonitoringController(IMediator mediator) => _mediator = mediator;

    /// <summary>The same report the watchdog alerts from: queue backlogs, recent failures, overdue reviews, stalled jobs.</summary>
    [HttpGet("background")]
    [Authorize(Policy = Permissions.MonitoringView)]
    [ProducesResponseType(typeof(ApiResponse<BackgroundHealthReport>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBackgroundHealth(CancellationToken cancellationToken)
        => Success(await _mediator.Send(new GetBackgroundHealthQuery(), cancellationToken), "Background health retrieved successfully.");

    /// <summary>
    /// Raises one test alert through the real alert path. If Sentry is configured, an event
    /// "[BackgroundJob:Test][TestAlert]" appears and the alert rule should email within a minute or two.
    /// </summary>
    [HttpPost("test-alert")]
    [Authorize(Policy = Permissions.MonitoringManage)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> SendTestAlert(CancellationToken cancellationToken)
    {
        await _mediator.Send(new SendTestAlertCommand(), cancellationToken);
        return Success("تم إرسال تنبيه تجريبي. لو Sentry مضبوط هيوصلك إيميل خلال دقيقة أو اتنين.", StatusCodes.Status200OK);
    }
}
