using Gam3eya.API.Common;
using Gam3eya.Application.Features.CashPaymentRequests.Commands.CancelCashPaymentRequest;
using Gam3eya.Application.Features.CashPaymentRequests.Commands.ConfirmCashPaymentRequest;
using Gam3eya.Application.Features.CashPaymentRequests.Commands.RejectCashPaymentRequest;
using Gam3eya.Application.Features.CashPaymentRequests.Commands.RequestCashPayment;
using Gam3eya.Application.Features.CashPaymentRequests.Dtos;
using Gam3eya.Application.Features.CashPaymentRequests.Queries.GetCashPaymentRequestById;
using Gam3eya.Application.Features.CashPaymentRequests.Queries.GetGroupCashPaymentRequests;
using Gam3eya.Application.Features.CashPaymentRequests.Queries.GetMyCashPaymentRequests;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    [Route("api")]
    [Authorize]
    public class CashPaymentRequestsController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public CashPaymentRequestsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// Self-service cash payment claim: a member (or an active
        /// guarantor for them) reports having paid cash. This does NOT
        /// record a Payment or touch any Installment - it only creates a
        /// PendingConfirmation request that an Owner/Manager/Collector
        /// (other than the requester) must confirm before it takes effect.
        /// See ConfirmCashPaymentRequest below.
        ///
        /// Requires an <c>Idempotency-Key</c> header: a retry with the
        /// same key and body returns the original request instead of
        /// creating a duplicate claim.
        /// </summary>
        [HttpPost("groups/{groupId:guid}/cash-payment-requests")]
        [Idempotent]
        [ProducesResponseType(typeof(ApiResponse<CashPaymentRequestResponse>), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> RequestCashPayment(
            Guid groupId,
            [FromBody] CreateCashPaymentRequestRequest request,
            CancellationToken cancellationToken)
        {
            var command = new RequestCashPaymentCommand(
                groupId,
                request.GroupMemberId,
                request.Amount,
                request.Notes,
                request.Allocations);

            var result = await _mediator.Send(command, cancellationToken);

            return CreatedResponse(result, "تم إرسال طلب الدفع الكاش، بانتظار تأكيد المحصّل/المدير.");
        }

        /// <summary>
        /// The collector/manager queue for a group - defaults to
        /// PendingConfirmation only unless a Status filter is given.
        /// </summary>
        [HttpGet("groups/{groupId:guid}/cash-payment-requests")]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<CashPaymentRequestResponse>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetGroupCashPaymentRequests(
            Guid groupId,
            [FromQuery] GroupCashPaymentRequestQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            CashPaymentRequestStatus? status = null;
            if (!string.IsNullOrWhiteSpace(parameters.Status)
                && Enum.TryParse<CashPaymentRequestStatus>(parameters.Status, ignoreCase: true, out var parsed))
            {
                status = parsed;
            }

            var query = new GetGroupCashPaymentRequestsQuery(
                groupId,
                parameters.PageNumber,
                parameters.PageSize,
                status);

            var result = await _mediator.Send(query, cancellationToken);

            return Success(result, "تم جلب طلبات الدفع الكاش بنجاح.");
        }

        /// <summary>Every cash payment request the current user has ever submitted, across every group.</summary>
        [HttpGet("cash-payment-requests/my")]
        [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<CashPaymentRequestResponse>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMyCashPaymentRequests(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMyCashPaymentRequestsQuery(), cancellationToken);

            return Success(result, "تم جلب طلباتك بنجاح.");
        }

        /// <summary>Returns a single request's details. Returns 404 for both a nonexistent request and one the caller has no access to.</summary>
        [HttpGet("cash-payment-requests/{id:guid}")]
        [ProducesResponseType(typeof(ApiResponse<CashPaymentRequestResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetCashPaymentRequestById(Guid id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetCashPaymentRequestByIdQuery(id), cancellationToken);

            return Success(result, "تم جلب الطلب بنجاح.");
        }

        /// <summary>
        /// Confirms a pending cash claim was actually received, creating
        /// the resulting Payment. Requires Owner/Manager/Collector, and
        /// can never be the same person who submitted the request.
        ///
        /// Requires an <c>Idempotency-Key</c> header: a retry with the
        /// same key and body returns the original confirmation result
        /// instead of failing on the request's now-already-Confirmed
        /// state.
        /// </summary>
        [HttpPost("cash-payment-requests/{id:guid}/confirm")]
        [Idempotent]
        [ProducesResponseType(typeof(ApiResponse<CashPaymentRequestResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ConfirmCashPaymentRequest(Guid id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ConfirmCashPaymentRequestCommand(id), cancellationToken);

            return Success(result, "تم تأكيد الدفعة وتسجيلها بنجاح.");
        }

        /// <summary>
        /// Declines a pending cash claim - a reason is mandatory. Requires
        /// Owner/Manager/Collector.
        ///
        /// Requires an <c>Idempotency-Key</c> header for the same reasons
        /// as the other mutating actions on this controller.
        /// </summary>
        [HttpPost("cash-payment-requests/{id:guid}/reject")]
        [Idempotent]
        [ProducesResponseType(typeof(ApiResponse<CashPaymentRequestResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> RejectCashPaymentRequest(
            Guid id,
            [FromBody] RejectCashPaymentRequestRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new RejectCashPaymentRequestCommand(id, request.Reason), cancellationToken);

            return Success(result, "تم رفض طلب الدفع.");
        }

        /// <summary>Withdraws the caller's own still-pending request. Only the original requester may cancel.</summary>
        [HttpPost("cash-payment-requests/{id:guid}/cancel")]
        [Idempotent]
        [ProducesResponseType(typeof(ApiResponse<CashPaymentRequestResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CancelCashPaymentRequest(Guid id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CancelCashPaymentRequestCommand(id), cancellationToken);

            return Success(result, "تم إلغاء الطلب.");
        }
    }
}
