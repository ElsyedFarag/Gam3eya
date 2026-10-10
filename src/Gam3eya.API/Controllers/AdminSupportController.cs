using Gam3eya.API.Common;
using Gam3eya.Application.Features.Support.Commands;
using Gam3eya.Application.Features.Support.Dtos;
using Gam3eya.Application.Features.Support.Queries;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    /// <summary>
    /// The support team's queue and management actions. Restricted to
    /// SuperAdmin/Admin here as defense in depth on top of the same
    /// GroupAuthorizationGuard.IsGlobalAdmin check inside each handler.
    /// Reading a single ticket and replying to it reuse the shared
    /// /api/support/tickets/{id} endpoints (see SupportController).
    /// </summary>
    [Route("api/admin/support")]
    [Authorize(Policy = Permissions.Staff)]
    public class AdminSupportController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public AdminSupportController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet("tickets")]
        [Authorize(Policy = Permissions.SupportHandle)]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<AdminSupportTicketListItem>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetTickets(
            [FromQuery] AdminSupportTicketsQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetAdminSupportTicketsQuery(
                    parameters.PageNumber,
                    parameters.PageSize,
                    parameters.Status,
                    parameters.Priority,
                    parameters.Category,
                    parameters.Assignee,
                    parameters.Search),
                cancellationToken);

            return Success(result, "Support tickets retrieved successfully.");
        }

        [HttpGet("stats")]
        [Authorize(Policy = Permissions.SupportHandle)]
        [ProducesResponseType(typeof(ApiResponse<SupportStatsResponse>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetStats(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetSupportStatsQuery(), cancellationToken);

            return Success(result, "Support statistics retrieved successfully.");
        }

        /// <summary>Changes status, priority and/or assignee. Any field may be omitted, but at least one is required.</summary>
        [HttpPost("tickets/{id:guid}/update")]
        [Authorize(Policy = Permissions.SupportHandle)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> UpdateTicket(
            Guid id,
            [FromBody] UpdateSupportTicketRequest request,
            CancellationToken cancellationToken)
        {
            await _mediator.Send(
                new UpdateSupportTicketCommand(
                    id,
                    request.Status,
                    request.Priority,
                    request.AssignedToUserId,
                    request.ClearAssignment),
                cancellationToken);

            return Success(message:"Support ticket updated.");
        }
    }
}
