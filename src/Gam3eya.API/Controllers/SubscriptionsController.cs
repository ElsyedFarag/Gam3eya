using Gam3eya.API.Common;
using Gam3eya.Application.Features.Subscriptions.Commands.CancelSubscription;
using Gam3eya.Application.Features.Subscriptions.Commands.InitiateSubscriptionPayment;
using Gam3eya.Application.Features.Subscriptions.Dtos;
using Gam3eya.Application.Features.Subscriptions.Queries.GetMySubscription;
using Gam3eya.Application.Features.Subscriptions.Queries.GetPlans;
using Gam3eya.Application.Features.Subscriptions.Queries.GetSubscriptionTransactionStatus;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    [Route("api/subscriptions")]
    [Authorize]
    public class SubscriptionsController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public SubscriptionsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// Public pricing list - every active/purchasable plan, ordered
        /// for display. Anonymous: shown on the pricing page before signup.
        /// </summary>
        [HttpGet("plans")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<PlanResponse>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetPlans(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetPlansQuery(), cancellationToken);

            return Success(result);
        }

        /// <summary>
        /// The caller's current subscription (plan, period, and current
        /// usage against the plan's limits). Creates a free-plan
        /// subscription on first call if the user never had one.
        /// </summary>
        [HttpGet("me")]
        [ProducesResponseType(typeof(ApiResponse<SubscriptionResponse>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMySubscription(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMySubscriptionQuery(), cancellationToken);

            return Success(result);
        }

        /// <summary>
        /// Starts an online-checkout payment via Paymob for a paid plan
        /// and returns the hosted checkout URL to redirect to. No plan
        /// change happens yet - see PaymentsController's shared Paymob
        /// webhook endpoint for where that actually happens, once Paymob
        /// confirms the money was captured.
        ///
        /// Requires an <c>Idempotency-Key</c> header: a retry sent with the
        /// same key and the same body returns the original checkout URL
        /// instead of opening a second checkout session with Paymob for
        /// the same intent. Reusing the same key with a different body
        /// returns 409.
        /// </summary>
        [HttpPost("checkout")]
        [Idempotent]
        [ProducesResponseType(typeof(ApiResponse<SubscriptionPaymentInitiationResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> InitiateCheckout(
            [FromBody] InitiateSubscriptionPaymentRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new InitiateSubscriptionPaymentCommand(request.PlanCode, request.BillingCycle),
                cancellationToken);

            return Success(result, "تم إنشاء رابط الدفع بنجاح.");
        }

        /// <summary>
        /// The trusted, DB-backed status of a subscription checkout
        /// attempt - backs the frontend's post-checkout landing page.
        /// </summary>
        [HttpGet("checkout/by-order/{merchantOrderId:guid}")]
        [ProducesResponseType(typeof(ApiResponse<SubscriptionTransactionStatusResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetCheckoutStatus(
            Guid merchantOrderId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetSubscriptionTransactionStatusQuery(merchantOrderId), cancellationToken);

            return Success(result);
        }

        /// <summary>
        /// Cancels renewal of the caller's paid subscription. Access to
        /// the already-paid-for period is unaffected - it keeps working
        /// until CurrentPeriodEnd, then the account is downgraded to the
        /// free plan automatically.
        ///
        /// Requires an <c>Idempotency-Key</c> header: a retry sent with the
        /// same key and the same body returns the original result instead
        /// of failing on the subscription's now-already-canceled state.
        /// </summary>
        [HttpPost("cancel")]
        [Idempotent]
        [ProducesResponseType(typeof(ApiResponse<SubscriptionResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Cancel(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CancelSubscriptionCommand(), cancellationToken);

            return Success(result, "تم إلغاء تجديد الاشتراك.");
        }
    }
}
