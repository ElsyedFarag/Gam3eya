using Gam3eya.API.Common;
using Gam3eya.Application.Features.Invitations.Commands.AcceptInvitation;
using Gam3eya.Application.Features.Invitations.Commands.RejectInvitation;
using Gam3eya.Application.Features.Invitations.Dtos;
using Gam3eya.Application.Features.Invitations.Queries.GetMyInvitations;
using Gam3eya.Application.Features.Members.Dtos;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    [Route("api/invitations")]
    [Authorize]
    public class InvitationsController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public InvitationsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// Lists invitations addressed to the current user, with
        /// pagination and optional status filtering.
        /// </summary>
        [HttpGet]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<InvitationResponse>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMyInvitations(
            [FromQuery] InvitationQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var query = new GetMyInvitationsQuery(
                parameters.PageNumber,
                parameters.PageSize,
                parameters.Status);

            var result = await _mediator.Send(query, cancellationToken);

            return Success(result, "Invitations retrieved successfully.");
        }

        /// <summary>
        /// Accepts a pending invitation addressed to the current user and
        /// creates the corresponding group membership. Returns 404 for a
        /// nonexistent token or a token not addressed to the caller.
        /// </summary>
        [HttpPost("{token}/accept")]
        [ProducesResponseType(typeof(ApiResponse<GroupMemberResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> AcceptInvitation(
            string token,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new AcceptInvitationCommand(token), cancellationToken);

            return Success(result, "Invitation accepted successfully.");
        }

        /// <summary>
        /// Rejects a pending invitation addressed to the current user.
        /// Returns 404 for a nonexistent token or a token not addressed to
        /// the caller.
        /// </summary>
        [HttpPost("{token}/reject")]
        [ProducesResponseType(typeof(ApiResponse<InvitationResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> RejectInvitation(
            string token,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new RejectInvitationCommand(token), cancellationToken);

            return Success(result, "Invitation rejected successfully.");
        }
    }
}