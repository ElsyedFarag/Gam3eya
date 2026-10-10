using Gam3eya.API.Common;
using Gam3eya.Application.Features.Members.Commands.ActivateMember;
using Gam3eya.Application.Features.Members.Commands.AddMember;
using Gam3eya.Application.Features.Members.Commands.RunGroupDraw;
using Gam3eya.Application.Features.Members.Commands.SuspendMember;
using Gam3eya.Application.Features.Members.Commands.UpdateMember;
using Gam3eya.Application.Features.Members.Commands.WithdrawMember;
using Gam3eya.Application.Features.Members.Dtos;
using Gam3eya.Application.Features.Members.Queries.GetGroupMembers;
using Gam3eya.Application.Features.Members.Queries.GetMemberById;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    [Route("api/groups/{groupId:guid}/members")]
    [Authorize]
    public class MembersController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public MembersController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// Lists a group's members with pagination, search and filtering.
        /// Returns 404 if the caller has no access to the group.
        /// </summary>
        [HttpGet]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<GroupMemberResponse>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetGroupMembers(
            Guid groupId,
            [FromQuery] GroupMemberQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var query = new GetGroupMembersQuery(
                groupId,
                parameters.PageNumber,
                parameters.PageSize,
                parameters.Search,
                parameters.Status,
                parameters.Role);

            var result = await _mediator.Send(query, cancellationToken);

            return Success(result, "Members retrieved successfully.");
        }

        /// <summary>
        /// Returns a single member's details. Returns 404 for both a
        /// nonexistent member and a member the caller has no access to.
        /// </summary>
        [HttpGet("{memberId:guid}")]
        [ProducesResponseType(typeof(ApiResponse<GroupMemberResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetMemberById(
            Guid groupId,
            Guid memberId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMemberByIdQuery(groupId, memberId), cancellationToken);

            return Success(result, "Member retrieved successfully.");
        }

        /// <summary>
        /// Adds a new member to the group. CollectionOrder and
        /// ContributionAmount are optional; when omitted the handler
        /// assigns the next free order and the group's standard amount.
        /// </summary>
        [HttpPost]
        [ProducesResponseType(typeof(ApiResponse<GroupMemberResponse>), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> AddMember(
            Guid groupId,
            [FromBody] AddGroupMemberRequest request,
            CancellationToken cancellationToken)
        {
            var command = new AddMemberCommand(
                groupId,
                request.UserId,
                request.Role,
                request.CollectionOrder,
                request.ContributionAmount);

            var result = await _mediator.Send(command, cancellationToken);

            return CreatedResponse(result, "Member added successfully.");
        }

        /// <summary>
        /// Updates a member's role, collection order and contribution
        /// amount. Changing the collection order is locked once the
        /// group's first cycle has started, unless the caller is a Super
        /// Admin.
        /// </summary>
        [HttpPut("{memberId:guid}")]
        [ProducesResponseType(typeof(ApiResponse<GroupMemberResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> UpdateMember(
            Guid groupId,
            Guid memberId,
            [FromBody] UpdateGroupMemberRequest request,
            CancellationToken cancellationToken)
        {
            var command = new UpdateMemberCommand(
                groupId,
                memberId,
                request.Role,
                request.CollectionOrder,
                request.ContributionAmount);

            var result = await _mediator.Send(command, cancellationToken);

            return Success(result, "Member updated successfully.");
        }

        /// <summary>Suspends an Active member.</summary>
        [HttpPost("{memberId:guid}/suspend")]
        [ProducesResponseType(typeof(ApiResponse<GroupMemberResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> SuspendMember(
            Guid groupId,
            Guid memberId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new SuspendMemberCommand(groupId, memberId), cancellationToken);

            return Success(result, "Member suspended successfully.");
        }

        /// <summary>Reactivates a Suspended member back to Active.</summary>
        [HttpPost("{memberId:guid}/activate")]
        [ProducesResponseType(typeof(ApiResponse<GroupMemberResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ActivateMember(
            Guid groupId,
            Guid memberId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ActivateMemberCommand(groupId, memberId), cancellationToken);

            return Success(result, "Member activated successfully.");
        }

        /// <summary>
        /// Runs the random draw ("قرعة") that assigns every Active member's
        /// CollectionOrder (their turn to receive the payout). Only allowed
        /// before the group's cycles have been generated; re-running it
        /// re-draws ALL active members together, since a partial re-draw
        /// could collide with orders left from a previous draw.
        /// </summary>
        [HttpPost("draw")]
        [ProducesResponseType(typeof(ApiResponse<GroupDrawResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> RunDraw(
            Guid groupId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new RunGroupDrawCommand(groupId), cancellationToken);

            return Success(result, "Draw completed successfully.");
        }

        /// <summary>Withdraws an Active member from the group permanently.</summary>
        [HttpPost("{memberId:guid}/withdraw")]
        [ProducesResponseType(typeof(ApiResponse<GroupMemberResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> WithdrawMember(
            Guid groupId,
            Guid memberId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new WithdrawMemberCommand(groupId, memberId), cancellationToken);

            return Success(result, "Member withdrawn successfully.");
        }
    }
}
