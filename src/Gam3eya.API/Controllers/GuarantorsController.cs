using Gam3eya.API.Common;
using Gam3eya.Application.Features.Guarantors.Commands.RequestGuarantor;
using Gam3eya.Application.Features.Guarantors.Commands.RespondToGuarantorRequest;
using Gam3eya.Application.Features.Guarantors.Commands.RevokeGuarantor;
using Gam3eya.Application.Features.Guarantors.Dtos;
using Gam3eya.Application.Features.Guarantors.Queries.GetMemberGuarantors;
using Gam3eya.Application.Features.Guarantors.Queries.GetMyGuarantees;
using Gam3eya.Application.Features.Guarantors.Queries.GetMyGuarantorRequests;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    /// <summary>
    /// Group/member-scoped: list a member's guarantors, or request a new one.
    /// </summary>
    [Route("api/groups/{groupId:guid}/members/{memberId:guid}/guarantors")]
    [Authorize]
    public class MemberGuarantorsController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public MemberGuarantorsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>Every guarantor row for this member (all statuses - Rejected/Revoked kept as visible history).</summary>
        [HttpGet]
        [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<GuarantorResponse>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetMemberGuarantors(
            Guid groupId, Guid memberId, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMemberGuarantorsQuery(groupId, memberId), cancellationToken);
            return Success(result, "تم استرجاع قائمة الضامنين بنجاح.");
        }

        /// <summary>
        /// Requests a guarantor for this member - takes effect only once
        /// the invited person accepts via POST /api/guarantors/{id}/respond.
        /// </summary>
        [HttpPost]
        [ProducesResponseType(typeof(ApiResponse<GuarantorResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> RequestGuarantor(
            Guid groupId,
            Guid memberId,
            [FromBody] RequestGuarantorDto request,
            CancellationToken cancellationToken)
        {
            var command = new RequestGuarantorCommand(groupId, memberId, request.GuarantorUserId);
            var result = await _mediator.Send(command, cancellationToken);
            return Success(result, "تم إرسال طلب الضمان بنجاح.");
        }
    }

    /// <summary>
    /// Personal endpoints: respond to / revoke a specific guarantor
    /// request, or list the current user's own requests/obligations.
    /// </summary>
    [Route("api/guarantors")]
    [Authorize]
    public class GuarantorsController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public GuarantorsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>Pending requests asking the current user to become a guarantor.</summary>
        [HttpGet("my-requests")]
        [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<GuarantorResponse>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMyGuarantorRequests(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMyGuarantorRequestsQuery(), cancellationToken);
            return Success(result, "تم استرجاع طلبات الضمان بنجاح.");
        }

        /// <summary>Members the current user is actively guaranteeing right now, across every group.</summary>
        [HttpGet("my-guarantees")]
        [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<GuarantorResponse>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMyGuarantees(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMyGuaranteesQuery(), cancellationToken);
            return Success(result, "تم استرجاع قائمة الضمانات بنجاح.");
        }

        /// <summary>Accept or decline a guarantor request - only the invited person may respond.</summary>
        [HttpPost("{id:guid}/respond")]
        [ProducesResponseType(typeof(ApiResponse<GuarantorResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Respond(
            Guid id, [FromBody] RespondToGuarantorRequestDto request, CancellationToken cancellationToken)
        {
            var command = new RespondToGuarantorRequestCommand(id, request.Accept, request.RejectionReason);
            var result = await _mediator.Send(command, cancellationToken);
            return Success(result, request.Accept ? "تم قبول طلب الضمان." : "تم رفض طلب الضمان.");
        }

        /// <summary>Ends an Active guarantee - callable by the group's Owner/Manager, or by the guarantor themselves.</summary>
        [HttpPost("{id:guid}/revoke")]
        [ProducesResponseType(typeof(ApiResponse<GuarantorResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Revoke(
            Guid id, [FromBody] RevokeGuarantorDto request, CancellationToken cancellationToken)
        {
            var command = new RevokeGuarantorCommand(id, request.Reason);
            var result = await _mediator.Send(command, cancellationToken);
            return Success(result, "تم إلغاء الضمان بنجاح.");
        }
    }

    public class RequestGuarantorDto
    {
        public Guid GuarantorUserId { get; set; }
    }

    public class RespondToGuarantorRequestDto
    {
        public bool Accept { get; set; }
        public string? RejectionReason { get; set; }
    }

    public class RevokeGuarantorDto
    {
        public string? Reason { get; set; }
    }
}
