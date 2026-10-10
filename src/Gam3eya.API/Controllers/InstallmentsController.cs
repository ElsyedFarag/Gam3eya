using Gam3eya.API.Common;
using Gam3eya.Application.Features.Installments.Dtos;
using Gam3eya.Application.Features.Installments.Queries.GetGroupInstallments;
using Gam3eya.Application.Features.Installments.Queries.GetInstallmentById;
using Gam3eya.Application.Features.Installments.Queries.GetMemberInstallments;
using Gam3eya.Application.Features.Installments.Queries.GetOverdueInstallments;
using Gam3eya.Application.Features.Installments.Queries.GetUpcomingInstallments;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    [Route("api/installments")]
    [Authorize]
    public class InstallmentsController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public InstallmentsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// Lists a group's installments with pagination and optional status
        /// filtering. Returns 404 if the caller has no access to the group.
        /// </summary>
        [HttpGet("~/api/groups/{groupId:guid}/installments")]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<InstallmentResponse>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetGroupInstallments(
            Guid groupId,
            [FromQuery] GroupInstallmentQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var query = new GetGroupInstallmentsQuery(
                groupId,
                parameters.PageNumber,
                parameters.PageSize,
                parameters.Status);

            var result = await _mediator.Send(query, cancellationToken);

            return Success(result, "Installments retrieved successfully.");
        }

        /// <summary>
        /// Lists a specific member's installments across their group.
        /// Returns 404 for both a nonexistent member and a member the
        /// caller has no access to.
        /// </summary>
        [HttpGet("~/api/members/{memberId:guid}/installments")]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<InstallmentResponse>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetMemberInstallments(
            Guid memberId,
            [FromQuery] MemberInstallmentQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var query = new GetMemberInstallmentsQuery(
                memberId,
                parameters.PageNumber,
                parameters.PageSize,
                parameters.Status);

            var result = await _mediator.Send(query, cancellationToken);

            return Success(result, "Member installments retrieved successfully.");
        }

        /// <summary>
        /// Lists overdue installments. Global admins see the whole system
        /// (optionally narrowed with GroupId); everyone else only ever sees
        /// installments tied to their own membership.
        /// </summary>
        [HttpGet("overdue")]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<InstallmentResponse>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetOverdueInstallments(
            [FromQuery] OverdueInstallmentQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var query = new GetOverdueInstallmentsQuery(
                parameters.PageNumber,
                parameters.PageSize,
                parameters.GroupId);

            var result = await _mediator.Send(query, cancellationToken);

            return Success(result, "Overdue installments retrieved successfully.");
        }

        /// <summary>
        /// Lists installments due within the next DaysAhead days (default
        /// 30) that aren't fully paid yet. Same scoping rules as the
        /// overdue endpoint.
        /// </summary>
        [HttpGet("upcoming")]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<InstallmentResponse>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetUpcomingInstallments(
            [FromQuery] UpcomingInstallmentQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var query = new GetUpcomingInstallmentsQuery(
                parameters.PageNumber,
                parameters.PageSize,
                parameters.GroupId,
                parameters.DaysAhead);

            var result = await _mediator.Send(query, cancellationToken);

            return Success(result, "Upcoming installments retrieved successfully.");
        }

        /// <summary>
        /// Returns a single installment's details. Returns 404 for both a
        /// nonexistent installment and one the caller has no access to.
        /// </summary>
        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(ApiResponse<InstallmentResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetInstallmentById(Guid id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetInstallmentByIdQuery(id), cancellationToken);

            return Success(result, "Installment retrieved successfully.");
        }
    }
}
