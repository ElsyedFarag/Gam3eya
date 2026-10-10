using Gam3eya.API.Common;
using Gam3eya.Application.Features.Cycles.Commands.GenerateGroupCycles;
using Gam3eya.Application.Features.Cycles.Dtos;
using Gam3eya.Application.Features.Cycles.Queries.GetCycleById;
using Gam3eya.Application.Features.Cycles.Queries.GetGroupCycles;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    [Route("api/groups/{groupId:guid}/cycles")]
    [Authorize]
    public class CyclesController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public CyclesController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// Lists a group's cycles with pagination and optional status
        /// filtering. Returns 404 if the caller has no access to the group.
        /// </summary>
        [HttpGet]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<GroupCycleResponse>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetGroupCycles(
            Guid groupId,
            [FromQuery] GroupCycleQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var query = new GetGroupCyclesQuery(
                groupId,
                parameters.PageNumber,
                parameters.PageSize,
                parameters.Status);

            var result = await _mediator.Send(query, cancellationToken);

            return Success(result, "Cycles retrieved successfully.");
        }

        /// <summary>
        /// Returns a single cycle's details. Returns 404 for both a
        /// nonexistent cycle and a cycle the caller has no access to.
        /// </summary>
        [HttpGet("{cycleId:guid}")]
        [ProducesResponseType(typeof(ApiResponse<GroupCycleResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetCycleById(
            Guid groupId,
            Guid cycleId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetCycleByIdQuery(groupId, cycleId), cancellationToken);

            return Success(result, "Cycle retrieved successfully.");
        }

        /// <summary>
        /// Generates every Cycle, Installment and (Pending) Payout for an
        /// Active group in a single atomic operation, based on the group's
        /// Frequency/StartDate and its active members' CollectionOrder. Can
        /// only be called once per group - calling it again once cycles
        /// already exist returns 409 Conflict.
        /// </summary>
        [HttpPost("generate")]
        [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<GroupCycleResponse>>), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> GenerateGroupCycles(
            Guid groupId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GenerateGroupCyclesCommand(groupId), cancellationToken);

            return CreatedResponse(result, "Cycles generated successfully.");
        }
    }
}
