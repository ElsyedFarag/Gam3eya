using Gam3eya.API.Common;
using Gam3eya.Application.Features.Payouts.Commands.CancelPayout;
using Gam3eya.Application.Features.Payouts.Commands.PayPayout;
using Gam3eya.Application.Features.Payouts.Commands.RequestPayout;
using Gam3eya.Application.Features.Payouts.Dtos;
using Gam3eya.Application.Features.Payouts.Queries.GetGroupPayouts;
using Gam3eya.Application.Features.Payouts.Queries.GetPayoutById;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    [Route("api/payouts")]
    [Authorize]
    public class PayoutsController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public PayoutsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// Lists a group's payouts with pagination and optional filtering
        /// by status, cycle and beneficiary. Returns 404 if the caller has
        /// no access to the group.
        /// </summary>
        [HttpGet("~/api/groups/{groupId:guid}/payouts")]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<PayoutResponse>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetGroupPayouts(
            Guid groupId,
            [FromQuery] GroupPayoutQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var query = new GetGroupPayoutsQuery(
                groupId,
                parameters.PageNumber,
                parameters.PageSize,
                parameters.Status,
                parameters.CycleId,
                parameters.BeneficiaryMemberId);

            var result = await _mediator.Send(query, cancellationToken);

            return Success(result, "Group payouts retrieved successfully.");
        }

        /// <summary>
        /// Returns a single payout's details. Returns 404 for both a
        /// nonexistent payout and one the caller has no access to.
        /// </summary>
        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(ApiResponse<PayoutResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetPayoutById(Guid id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetPayoutByIdQuery(id), cancellationToken);

            return Success(result, "Payout retrieved successfully.");
        }

        /// <summary>
        /// Beneficiary self-service claim: the payout's own beneficiary (or
        /// a global admin) credits the amount straight into their own
        /// in-system wallet instead of waiting for an Owner/Manager to
        /// record it. See PayoutWalletCredit for the shared settlement
        /// logic - identical to what ManagerPayPayout does, just triggered
        /// by the beneficiary themselves.
        ///
        /// Requires an <c>Idempotency-Key</c> header: a retry with the same
        /// key and body returns the original result instead of failing on
        /// the payout's now-already-Paid state.
        /// </summary>
        [HttpPost("{id:guid}/request-vodafone-cash")]
        [Idempotent]
        [ProducesResponseType(typeof(ApiResponse<PayoutResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> RequestVodafoneCashPayout(
            Guid id,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new RequestPayoutCommand(id), cancellationToken);

            return Success(result, "تم إضافة مستحقك إلى رصيد محفظتك بنجاح.");
        }

        /// <summary>
        /// Marks a Pending payout as Paid. Rejects a payout that's already
        /// Paid or Cancelled, and rejects paying a second payout for a
        /// cycle that already has a Paid one. Requires the caller to be a
        /// global admin or an active Owner/Manager member of the group.
        ///
        /// Requires an <c>Idempotency-Key</c> header: a retry sent with the
        /// same key and the same body returns the original payout result
        /// instead of failing on the payout's now-already-Paid state.
        /// Reusing the same key with a different body returns 409.
        /// </summary>
        [HttpPost("{id:guid}/pay")]
        [Idempotent]
        [ProducesResponseType(typeof(ApiResponse<PayoutResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> PayPayout(
            Guid id,
            [FromBody] PayPayoutRequest request,
            CancellationToken cancellationToken)
        {
            var command = new PayPayoutCommand(id, request.Notes, request.PayoutDate);

            var result = await _mediator.Send(command, cancellationToken);

            return Success(result, "Payout paid successfully.");
        }

        /// <summary>
        /// Cancels a Pending payout instead of deleting it. A payout that's
        /// already Paid can never be cancelled here. A reason is
        /// mandatory. Requires the caller to be a global admin or an
        /// active Owner/Manager member of the group.
        ///
        /// Requires an <c>Idempotency-Key</c> header: a retry sent with the
        /// same key and the same body returns the original cancellation
        /// result instead of failing on the payout's now-already-Cancelled
        /// state. Reusing the same key with a different body returns 409.
        /// </summary>
        [HttpPost("{id:guid}/cancel")]
        [Idempotent]
        [ProducesResponseType(typeof(ApiResponse<PayoutResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CancelPayout(
            Guid id,
            [FromBody] CancelPayoutRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CancelPayoutCommand(id, request.Reason), cancellationToken);

            return Success(result, "Payout cancelled successfully.");
        }
    }
}
