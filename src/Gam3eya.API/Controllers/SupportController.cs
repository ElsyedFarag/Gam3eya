using Gam3eya.API.Common;
using Gam3eya.Application.Features.Support.Commands;
using Gam3eya.Application.Features.Support.Dtos;
using Gam3eya.Application.Features.Support.Queries;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Gam3eya.API.Controllers
{
    /// <summary>
    /// Customer support from the member's side: open a ticket, follow the
    /// conversation, reply, close it, and rate the service. The same
    /// GET-one and POST-reply endpoints are also what support staff use to
    /// work a ticket - each handler decides from the caller's role what
    /// they may see/do (staff see internal notes and contact details; an
    /// ordinary member only ever reaches their own tickets, and someone
    /// else's id is a 404, never a 403).
    /// </summary>
    [Route("api/support")]
    [Authorize]
    public class SupportController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public SupportController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>Opens a new ticket with its first message.</summary>
        [HttpPost("tickets")]
        [EnableRateLimiting(RateLimiting.SupportPolicy)]
        [ProducesResponseType(typeof(ApiResponse<CreatedSupportTicketResponse>), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CreateTicket(
            [FromBody] CreateSupportTicketRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new CreateSupportTicketCommand(request.Subject, request.Category, request.Message),
                cancellationToken);

            return CreatedResponse(result, "Support ticket created successfully.");
        }

        /// <summary>The caller's own tickets, most recently active first.</summary>
        [HttpGet("tickets")]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<SupportTicketListItem>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMyTickets(
            [FromQuery] SupportTicketsQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetMySupportTicketsQuery(parameters.PageNumber, parameters.PageSize, parameters.Status),
                cancellationToken);

            return Success(result, "Support tickets retrieved successfully.");
        }

        /// <summary>One ticket with its full conversation. 404 for a ticket that isn't yours (unless you are support staff).</summary>
        [HttpGet("tickets/{id:guid}")]
        [ProducesResponseType(typeof(ApiResponse<SupportTicketDetailResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetTicket(Guid id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetSupportTicketQuery(id), cancellationToken);

            return Success(result, "Support ticket retrieved successfully.");
        }

        /// <summary>Adds a message to a ticket. Only staff may set IsInternalNote.</summary>
        [HttpPost("tickets/{id:guid}/messages")]
        [EnableRateLimiting(RateLimiting.SupportPolicy)]
        [ProducesResponseType(typeof(ApiResponse<SupportMessageResponse>), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Reply(
            Guid id,
            [FromBody] ReplySupportTicketRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new ReplyToSupportTicketCommand(id, request.Body, request.IsInternalNote),
                cancellationToken);

            return CreatedResponse(result, "Message added successfully.");
        }

        /// <summary>The owner closing their own ticket.</summary>
        [HttpPost("tickets/{id:guid}/close")]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Close(Guid id, CancellationToken cancellationToken)
        {
            await _mediator.Send(new CloseSupportTicketCommand(id), cancellationToken);

            return Success(message:"Support ticket closed.");
        }

        /// <summary>Rates the support received (1-5), once, after the ticket is resolved or closed.</summary>
        [HttpPost("tickets/{id:guid}/rating")]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Rate(
            Guid id,
            [FromBody] RateSupportTicketRequest request,
            CancellationToken cancellationToken)
        {
            await _mediator.Send(
                new RateSupportTicketCommand(id, request.Rating, request.Comment),
                cancellationToken);

            return Success(message:"Thank you for your feedback.");
        }
    }
}
