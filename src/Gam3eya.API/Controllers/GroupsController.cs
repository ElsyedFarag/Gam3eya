using Gam3eya.API.Common;
using Gam3eya.Application.Features.Group.Commands.ActivateGroup;
using Gam3eya.Application.Features.Group.Commands.CancelGroup;
using Gam3eya.Application.Features.Group.Commands.CompleteGroup;
using Gam3eya.Application.Features.Group.Commands.CreateGroup;
using Gam3eya.Application.Features.Group.Commands.PauseGroup;
using Gam3eya.Application.Features.Group.Commands.ResumeGroup;
using Gam3eya.Application.Features.Group.Commands.UpdateGroup;
using Gam3eya.Application.Features.Group.Dtos;
using Gam3eya.Application.Features.Group.Queries.GetGroupById;
using Gam3eya.Application.Features.Group.Queries.GetGroups;
using Gam3eya.Application.Features.Invitations.Commands.CreateInvitation;
using Gam3eya.Application.Features.Invitations.Dtos;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    [Route("api/[controller]")]
    [Authorize]
    public class GroupsController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public GroupsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// Lists groups visible to the current user (all groups for
        /// Admin/SuperAdmin, otherwise only groups they are an active member
        /// of), with pagination, search and filtering.
        /// </summary>
        [HttpGet]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<GroupResponse>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetGroups(
            [FromQuery] GroupQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var query = new GetGroupsQuery(
                parameters.PageNumber,
                parameters.PageSize,
                parameters.Search,
                parameters.Status,
                parameters.Frequency);

            var result = await _mediator.Send(query, cancellationToken);

            return Success(result, "Groups retrieved successfully.");
        }

        /// <summary>
        /// Returns a single group's details. Returns 404 for both a
        /// nonexistent group and a group the caller has no access to.
        /// </summary>
        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(ApiResponse<GroupResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetGroupById(Guid id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetGroupByIdQuery(id), cancellationToken);

            return Success(result, "Group retrieved successfully.");
        }

        /// <summary>
        /// Creates a new group (Status = Draft). The caller becomes the
        /// group's Owner member automatically.
        /// </summary>
        [HttpPost]
        [ProducesResponseType(typeof(ApiResponse<GroupResponse>), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> CreateGroup(
            [FromBody] GroupRequest request,
            CancellationToken cancellationToken)
        {
            var command = new CreateGroupCommand(
                request.Name,
                request.Description,
                request.ContributionAmount,
                request.Frequency,
                request.StartDate,
                request.EndDate,
                request.Currency);

            var result = await _mediator.Send(command, cancellationToken);

            return CreatedResponse(result, "Group created successfully.");
        }

        /// <summary>
        /// Updates a group's details. Financial fields (contribution amount,
        /// frequency, start date, currency) are locked once the group's
        /// first cycle has started, unless the caller is a Super Admin.
        /// </summary>
        [HttpPut("{id:guid}")]
        [ProducesResponseType(typeof(ApiResponse<GroupResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> UpdateGroup(
            Guid id,
            [FromBody] GroupRequest request,
            CancellationToken cancellationToken)
        {
            var command = new UpdateGroupCommand(
                id,
                request.Name,
                request.Description,
                request.ContributionAmount,
                request.Frequency,
                request.StartDate,
                request.EndDate,
                request.Currency);

            var result = await _mediator.Send(command, cancellationToken);

            return Success(result, "Group updated successfully.");
        }

        /// <summary>
        /// Activates a Draft/Pending group after validating it has at least
        /// two active members with a complete, non-duplicated collection
        /// order.
        /// </summary>
        [HttpPost("{id:guid}/activate")]
        [ProducesResponseType(typeof(ApiResponse<GroupResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ActivateGroup(Guid id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ActivateGroupCommand(id), cancellationToken);

            return Success(result, "Group activated successfully.");
        }

        /// <summary>Pauses an Active group.</summary>
        [HttpPost("{id:guid}/pause")]
        [ProducesResponseType(typeof(ApiResponse<GroupResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> PauseGroup(Guid id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new PauseGroupCommand(id), cancellationToken);

            return Success(result, "Group paused successfully.");
        }

        /// <summary>Resumes a Paused group back to Active.</summary>
        [HttpPost("{id:guid}/resume")]
        [ProducesResponseType(typeof(ApiResponse<GroupResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ResumeGroup(Guid id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ResumeGroupCommand(id), cancellationToken);

            return Success(result, "Group resumed successfully.");
        }

        /// <summary>Marks an Active/Paused group as Completed.</summary>
        [HttpPost("{id:guid}/complete")]
        [ProducesResponseType(typeof(ApiResponse<GroupResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CompleteGroup(Guid id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CompleteGroupCommand(id), cancellationToken);

            return Success(result, "Group completed successfully.");
        }

        /// <summary>Cancels a group that has not been Completed/Cancelled yet.</summary>
        [HttpPost("{id:guid}/cancel")]
        [ProducesResponseType(typeof(ApiResponse<GroupResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CancelGroup(Guid id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CancelGroupCommand(id), cancellationToken);

            return Success(result, "Group cancelled successfully.");
        }


        /// <summary>
        /// Sends an invitation to a user to join the specified group.
        /// Only users authorized to manage the group can send invitations.
        /// </summary>
        [HttpPost("{groupId:guid}/invitations")]
        [ProducesResponseType(typeof(ApiResponse<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> CreateInvitation(
            Guid groupId,
            [FromBody] CreateInvitationRequest request,
            CancellationToken cancellationToken)
        {
            var command = new CreateInvitationCommand(
                groupId,
                request.InvitedUserId);

            var invitationId = await _mediator.Send(
                command,
                cancellationToken);

            return Success(
                invitationId,
                "Invitation sent successfully.");
        }
    }
}
