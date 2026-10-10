using System.Text.Json;
using Gam3eya.API.Common;
using Gam3eya.Application.Features.Payments.Commands.CreatePayment;
using Gam3eya.Application.Features.Payments.Commands.HandlePaymobWebhook;
using Gam3eya.Application.Features.Payments.Commands.InitiateGatewayPayment;
using Gam3eya.Application.Features.Payments.Commands.ReversePayment;
using Gam3eya.Application.Features.Payments.Common;
using Gam3eya.Application.Features.Payments.Dtos;
using Gam3eya.Application.Features.Payments.Queries.GetGatewayTransactionStatus;
using Gam3eya.Application.Features.Payments.Queries.GetGroupPayments;
using Gam3eya.Application.Features.Payments.Queries.GetMemberPayments;
using Gam3eya.Application.Features.Payments.Queries.GetPaymentById;
using Gam3eya.Application.Features.Payments.Queries.GetPaymentReceipt;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Gam3eya.API.Controllers
{
    [Route("api/payments")]
    [Authorize]
    public class PaymentsController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public PaymentsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// Records a payment and splits it across one or more installments.
        /// Every allocation amount is re-validated server-side against each
        /// installment's real remaining balance - the client only proposes
        /// the split. Requires the caller to be a global admin or an
        /// active Owner/Manager/Collector member of the group.
        ///
        /// Requires an <c>Idempotency-Key</c> header: a retry sent with the
        /// same key and the same body returns the originally-recorded
        /// payment instead of recording a second one. Reusing the same key
        /// with a different body returns 409.
        /// </summary>
        [HttpPost]
        [Idempotent]
        [ProducesResponseType(typeof(ApiResponse<PaymentResponse>), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CreatePayment(
            [FromBody] CreatePaymentRequest request,
            CancellationToken cancellationToken)
        {
            var command = new CreatePaymentCommand(
                request.GroupId,
                request.GroupMemberId,
                request.Amount,
                request.PaymentDate,
                request.PaymentMethod,
                request.ReferenceNumber,
                request.Notes,
                request.Allocations);

            var result = await _mediator.Send(command, cancellationToken);

            return CreatedResponse(result, "Payment recorded successfully.");
        }

        /// <summary>
        /// Starts an online-checkout payment via Paymob and returns the
        /// hosted checkout URL to redirect the customer to. Self-service:
        /// any authenticated member can pay their own installments this
        /// way, in addition to the usual Owner/Manager/Collector roles.
        /// No Payment is created yet - see the webhook endpoint below for
        /// where that actually happens, once Paymob confirms the money was
        /// captured.
        ///
        /// Requires an <c>Idempotency-Key</c> header: a retry sent with the
        /// same key and the same body returns the original checkout URL
        /// instead of opening a second checkout session with Paymob for
        /// the same intent. Reusing the same key with a different body
        /// returns 409.
        /// </summary>
        [HttpPost("gateway/paymob/initiate")]
        [Idempotent]
        [EnableRateLimiting(RateLimiting.PaymentInitiationPolicy)]
        [ProducesResponseType(typeof(ApiResponse<GatewayPaymentInitiationResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> InitiateGatewayPayment(
            [FromBody] InitiateGatewayPaymentRequest request,
            CancellationToken cancellationToken)
        {
            var command = new InitiateGatewayPaymentCommand(
                request.GroupId,
                request.GroupMemberId,
                request.Amount,
                request.Allocations);

            var result = await _mediator.Send(command, cancellationToken);

            return Success(result, "تم إنشاء رابط الدفع بنجاح.");
        }

        /// <summary>
        /// The trusted, DB-backed status of a gateway checkout attempt -
        /// backs the frontend's post-checkout landing page
        /// (/payments/gateway/result). See
        /// GetGatewayTransactionStatusQueryHandler for why this is safe to
        /// call with nothing but the order id from the URL Paymob
        /// redirected to.
        /// </summary>
        [HttpGet("gateway/transactions/by-order/{merchantOrderId:guid}")]
        [ProducesResponseType(typeof(ApiResponse<GatewayTransactionStatusResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetGatewayTransactionStatus(
            Guid merchantOrderId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetGatewayTransactionStatusQuery(merchantOrderId), cancellationToken);

            return Success(result);
        }

        /// <summary>
        /// Server-to-server callback Paymob calls once a transaction is
        /// processed (the "transaction processed callback"). Deliberately
        /// [AllowAnonymous]: Paymob has no session/JWT of ours to send, so
        /// trust comes entirely from the HMAC signature verified inside
        /// HandlePaymobWebhookCommand - nothing here is trusted before
        /// that check passes. Always returns 200 for anything it
        /// recognizes-but-ignores (already processed, unknown order,
        /// still-pending) so Paymob doesn't retry indefinitely; only a bad
        /// signature is rejected, as 401.
        /// </summary>
        [HttpPost("gateway/paymob/webhook")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> HandlePaymobWebhook(CancellationToken cancellationToken)
        {
            var hmac = Request.Query["hmac"].ToString();

            using var reader = new StreamReader(Request.Body);
            var rawBody = await reader.ReadToEndAsync(cancellationToken);

            using var document = JsonDocument.Parse(rawBody);

            // Paymob posts other callback shapes too (e.g. token/card
            // callbacks) that don't carry an "obj" - nothing for us to do
            // with those, acknowledge and move on.
            if (!document.RootElement.TryGetProperty("obj", out var transactionObj))
            {
                return Ok();
            }

            await _mediator.Send(
                new HandlePaymobWebhookCommand(transactionObj.GetRawText(), hmac),
                cancellationToken);

            return Ok();
        }

        /// <summary>
        /// Synchronous fallback for the moment the customer's browser
        /// bounces back from Paymob's hosted checkout to
        /// Paymob:RedirectionUrl (see SECRETS.md) - completes the exact
        /// same transaction the async webhook above would, by
        /// reconstructing its trusted JSON shape from this redirect's own
        /// query string (see PaymobRedirectMapper) and handing it to the
        /// very same HandlePaymobWebhookCommand.
        ///
        /// This exists because the redirect and the webhook are two
        /// independent deliveries from Paymob - a customer can be shown
        /// this redirect (money already captured on Paymob's side) even
        /// when the separate, async server-to-server webhook never
        /// reaches this server at all (a slow-to-wake host, a firewall, a
        /// misconfigured callback URL). Without this, that gap means a
        /// customer who was genuinely charged sees no credit anywhere in
        /// the app, indefinitely.
        ///
        /// Trusting this redirect the same way as the webhook is safe,
        /// not "trusting user input": Paymob documents this "Transaction
        /// Response Callback" HMAC specifically so a redirect can be
        /// verified this way, computed with the exact same shared secret
        /// over the exact same field list
        /// (PaymobPaymentGatewayService.HmacFieldOrder) as the webhook -
        /// nobody without that secret can produce a valid signature for
        /// it, regardless of which URL carries it. A tampered or replayed
        /// query string fails PaymobRedirectMapper + VerifyWebhookSignature
        /// exactly like a forged webhook body would.
        ///
        /// Idempotent and safe to call more than once, or alongside a
        /// webhook that does eventually arrive too - both ultimately hit
        /// HandlePaymobWebhookCommandHandler's own already-processed
        /// guard, so whichever delivery (redirect or webhook) gets there
        /// first wins and the other is a no-op.
        /// </summary>
        [HttpPost("gateway/paymob/confirm-redirect")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> ConfirmPaymobRedirect(CancellationToken cancellationToken)
        {
            var hmac = Request.Query["hmac"].ToString();
            if (string.IsNullOrWhiteSpace(hmac))
            {
                return BadRequest();
            }

            var query = Request.Query.ToDictionary(
                kv => kv.Key,
                kv => (string?)kv.Value.ToString());

            var objJson = PaymobRedirectMapper.ToWebhookObjJson(query);

            await _mediator.Send(new HandlePaymobWebhookCommand(objJson, hmac), cancellationToken);

            return Ok();
        }

        /// <summary>
        /// Returns a single payment's details, including its allocation
        /// across installments. Returns 404 for both a nonexistent payment
        /// and one the caller has no access to.
        /// </summary>
        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(ApiResponse<PaymentResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetPaymentById(Guid id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetPaymentByIdQuery(id), cancellationToken);

            return Success(result, "Payment retrieved successfully.");
        }

        /// <summary>
        /// Lists a group's payments with pagination and optional filtering
        /// by member, payment method, reversal state and date range.
        /// Returns 404 if the caller has no access to the group.
        /// </summary>
        [HttpGet("~/api/groups/{groupId:guid}/payments")]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<PaymentResponse>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetGroupPayments(
            Guid groupId,
            [FromQuery] GroupPaymentQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var query = new GetGroupPaymentsQuery(
                groupId,
                parameters.PageNumber,
                parameters.PageSize,
                parameters.MemberId,
                parameters.PaymentMethod,
                parameters.IsReversed,
                parameters.From,
                parameters.To);

            var result = await _mediator.Send(query, cancellationToken);

            return Success(result, "Group payments retrieved successfully.");
        }

        /// <summary>
        /// Lists a specific member's payments across their group. Returns
        /// 404 for both a nonexistent member and a member the caller has
        /// no access to.
        /// </summary>
        [HttpGet("~/api/members/{memberId:guid}/payments")]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<PaymentResponse>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetMemberPayments(
            Guid memberId,
            [FromQuery] MemberPaymentQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var query = new GetMemberPaymentsQuery(
                memberId,
                parameters.PageNumber,
                parameters.PageSize,
                parameters.PaymentMethod,
                parameters.IsReversed,
                parameters.From,
                parameters.To);

            var result = await _mediator.Send(query, cancellationToken);

            return Success(result, "Member payments retrieved successfully.");
        }

        /// <summary>
        /// Reverses a payment instead of deleting it: undoes its effect on
        /// every installment it was allocated to and keeps a full audit
        /// trail. Requires the caller to be a global admin or an active
        /// Owner/Manager member of the group. A reason is mandatory.
        ///
        /// Requires an <c>Idempotency-Key</c> header: a retry sent with the
        /// same key and the same body returns the original reversal result
        /// instead of failing on the payment's now-already-reversed state.
        /// Reusing the same key with a different body returns 409.
        /// </summary>
        [HttpPost("{id:guid}/reverse")]
        [Idempotent]
        [ProducesResponseType(typeof(ApiResponse<PaymentResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ReversePayment(
            Guid id,
            [FromBody] ReversePaymentRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ReversePaymentCommand(id, request.Reason), cancellationToken);

            return Success(result, "Payment reversed successfully.");
        }
        /// <summary>
        /// Renders and returns the payment's receipt as a PDF. PDF layout
        /// lives entirely in IReceiptPdfService (Infrastructure layer) -
        /// this action only turns the resulting bytes into a file
        /// response. Returns 404 for both a nonexistent payment and one
        /// the caller has no access to.
        /// </summary>
        [HttpGet("{id:guid}/receipt")]
        [Produces("application/pdf")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetReceipt(Guid id, CancellationToken cancellationToken)
        {
            var receipt = await _mediator.Send(new GetPaymentReceiptQuery(id), cancellationToken);

            return File(receipt.Content, "application/pdf", receipt.FileName);
        }
    }
}
