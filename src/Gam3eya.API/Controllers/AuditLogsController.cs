using Gam3eya.API.Common;
using Gam3eya.Application.Features.AuditLogs.Dtos;
using Gam3eya.Application.Features.AuditLogs.Queries.ExportAuditLogs;
using Gam3eya.Application.Features.AuditLogs.Queries.GetAuditLogFilterOptions;
using Gam3eya.Application.Features.AuditLogs.Queries.GetAuditLogs;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    [Route("api/audit-logs")]
    [Authorize(Policy = Permissions.Staff)]
    public class AuditLogsController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public AuditLogsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// Lists AuditLog entries, paginated and filterable by entity,
        /// user, action and date range. Restricted to global admins - the
        /// [Authorize(Roles=...)] here is defense in depth on top of the
        /// same check inside the handler.
        /// </summary>
        [HttpGet]
        [Authorize(Policy = Permissions.AuditView)]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<AuditLogResponse>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetAuditLogs(
            [FromQuery] AuditLogQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var query = new GetAuditLogsQuery(
                parameters.PageNumber,
                parameters.PageSize,
                parameters.EntityName,
                parameters.EntityId,
                parameters.UserId,
                parameters.Action,
                parameters.From,
                parameters.To);

            var result = await _mediator.Send(query, cancellationToken);

            return Success(result, "Audit logs retrieved successfully.");
        }

        /// <summary>Distinct entity names and actions present in the log, for the UI's filter dropdowns.</summary>
        [HttpGet("filters")]
        [Authorize(Policy = Permissions.AuditView)]
        [ProducesResponseType(typeof(ApiResponse<AuditLogFilterOptions>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetFilterOptions(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetAuditLogFilterOptionsQuery(), cancellationToken);

            return Success(result, "Audit log filter options retrieved successfully.");
        }

        /// <summary>
        /// Downloads the entries matching the same filters as the list as a
        /// CSV file (capped at 10,000 rows; see the X-Export-Truncated header).
        /// </summary>
        [HttpGet("export")]
        [Authorize(Policy = Permissions.AuditView)]
        [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
        public async Task<IActionResult> Export(
            [FromQuery] AuditLogQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new ExportAuditLogsQuery(
                    parameters.EntityName,
                    parameters.EntityId,
                    parameters.UserId,
                    parameters.Action,
                    parameters.From,
                    parameters.To),
                cancellationToken);

            Response.Headers["X-Export-Truncated"] = result.Truncated ? "true" : "false";
            Response.Headers["X-Export-Row-Count"] = result.RowCount.ToString();

            return File(result.Content, "text/csv; charset=utf-8", $"audit-logs-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv");
        }
    }
}
