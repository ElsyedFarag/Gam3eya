using Gam3eya.API.Common;
using Gam3eya.Application.Features.Wallet.Commands.InitiateWalletTopUp;
using Gam3eya.Application.Features.Wallet.Commands.PayInstallmentFromWallet;
using Gam3eya.Application.Features.Wallet.Commands.RequestWalletWithdrawal;
using Gam3eya.Application.Features.Wallet.Dtos;
using Gam3eya.Application.Features.Wallet.Queries.GetMyWallet;
using Gam3eya.Application.Features.Wallet.Commands.CreateFawryReference;
using Gam3eya.Application.Features.Wallet.Commands.StartMobileWalletPayment;
using Gam3eya.Application.Features.Wallet.Commands.SubmitInstaPayReference;
using Gam3eya.Application.Features.Wallet.Queries.GetInstaPayTopUp;
using Gam3eya.Application.Features.Wallet.Queries.GetMyOpenTopUps;
using Gam3eya.Application.Features.Wallet.Queries.GetNativeTopUp;
using Gam3eya.Application.Features.Wallet.Queries.GetMyWalletTransactions;
using Gam3eya.Application.Features.Wallet.Queries.GetMyWalletWithdrawals;
using Gam3eya.Application.Features.Wallet.Queries.GetWalletTopUpMethods;
using Gam3eya.Application.Features.Wallet.Queries.GetWalletTopUpStatus;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Gam3eya.API.Controllers
{
    /// <summary>
    /// The member-facing side of the wallet feature - admin review of
    /// withdrawal requests lives in AdminController alongside the rest
    /// of the back-office surface, same split as KycController/KYC.
    /// </summary>
    [Route("api/wallet")]
    [Authorize]
    public class WalletController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public WalletController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet]
        [ProducesResponseType(typeof(ApiResponse<MyWalletResponse>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMyWallet(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMyWalletQuery(), cancellationToken);
            return Success(result);
        }

        [HttpGet("transactions")]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<WalletTransactionResponse>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMyTransactions(
            [FromQuery] int pageNumber,
            [FromQuery] int pageSize,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetMyWalletTransactionsQuery(pageNumber <= 0 ? 1 : pageNumber, pageSize <= 0 ? 20 : pageSize),
                cancellationToken);

            return Success(result);
        }

        /// <summary>The top-up methods (card, mobile wallets, InstaPay, Fawry) that are set up on this server.</summary>
        [HttpGet("top-up/methods")]
        [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<WalletTopUpMethodResponse>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetTopUpMethods(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetWalletTopUpMethodsQuery(), cancellationToken);
            return Success(result);
        }

        /// <summary>The caller's unfinished top-ups that have an in-app screen (InstaPay / mobile wallet / Fawry).</summary>
        [HttpGet("top-up/open")]
        [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<OpenTopUpListItem>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMyOpenTopUps(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMyOpenTopUpsQuery(), cancellationToken);
            return Success(result);
        }

        /// <summary>State of one in-app mobile-wallet / Fawry top-up (owner only).</summary>
        [HttpGet("top-up/{transactionId:guid}/payment")]
        [ProducesResponseType(typeof(ApiResponse<NativeTopUpResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetNativeTopUp(Guid transactionId, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetNativeTopUpQuery(transactionId), cancellationToken);
            return Success(result);
        }

        /// <summary>"Pay by SMS with your wallet number": opens the Paymob wallet payment. Credits nothing - the webhook does, once the member pays.</summary>
        [HttpPost("top-up/{transactionId:guid}/mobile-wallet")]
        [EnableRateLimiting(RateLimiting.PaymentInitiationPolicy)]
        [ProducesResponseType(typeof(ApiResponse<MobileWalletPaymentResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> StartMobileWalletPayment(
            Guid transactionId,
            [FromBody] StartMobileWalletPaymentRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new StartMobileWalletPaymentCommand(transactionId, request.PhoneNumber), cancellationToken);
            return Success(result, "تم إرسال رسالة قصيرة برابط الدفع.");
        }

        /// <summary>"إنشاء كود مرجعي": issues (or returns the already-issued) Fawry reference code for this top-up.</summary>
        [HttpPost("top-up/{transactionId:guid}/fawry")]
        [EnableRateLimiting(RateLimiting.PaymentInitiationPolicy)]
        [ProducesResponseType(typeof(ApiResponse<FawryReferenceResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CreateFawryReference(Guid transactionId, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CreateFawryReferenceCommand(transactionId), cancellationToken);
            return Success(result, "تم إنشاء كود الدفع.");
        }

        /// <summary>One manual InstaPay top-up: amount to transfer, receiver, and where it stands (owner only).</summary>
        [HttpGet("top-up/{transactionId:guid}/instapay")]
        [ProducesResponseType(typeof(ApiResponse<InstaPayTopUpResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetInstaPayTopUp(Guid transactionId, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetInstaPayTopUpQuery(transactionId), cancellationToken);
            return Success(result);
        }

        /// <summary>Step 2 of a manual InstaPay top-up: the transfer's reference number. Moves it to admin review - nothing is credited yet.</summary>
        [HttpPost("top-up/{transactionId:guid}/instapay/reference")]
        [EnableRateLimiting(RateLimiting.PaymentInitiationPolicy)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> SubmitInstaPayReference(
            Guid transactionId,
            [FromBody] SubmitInstaPayReferenceRequest request,
            CancellationToken cancellationToken)
        {
            await _mediator.Send(new SubmitInstaPayReferenceCommand(transactionId, request.ReferenceNumber), cancellationToken);
            return Success(message: "تم استلام الرقم المرجعي وجاري مراجعة التحويل.");
        }

        /// <summary>The caller's own most recent withdrawal requests (Pending / Completed / Rejected).</summary>
        [HttpGet("withdrawals")]
        [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<MyWalletWithdrawalResponse>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMyWithdrawals(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMyWalletWithdrawalsQuery(), cancellationToken);
            return Success(result);
        }

        /// <summary>Returns a Paymob checkout URL - the frontend redirects the browser there; the wallet is only actually credited once Paymob's webhook confirms success (see HandlePaymobWebhookCommand).</summary>
        [HttpPost("top-up")]
        [Idempotent]
        [EnableRateLimiting(RateLimiting.PaymentInitiationPolicy)]
        [ProducesResponseType(typeof(ApiResponse<WalletTopUpInitiationResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> TopUp(InitiateWalletTopUpCommand command, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(command, cancellationToken);
            return Success(result);
        }

        /// <summary>
        /// The trusted, DB-backed status (Pending / Completed / Failed) of one
        /// of the caller's own top-ups, looked up by the id POST /wallet/top-up
        /// returned. Another user's top-up is a 404.
        /// </summary>
        [HttpGet("top-up/{transactionId:guid}")]
        [ProducesResponseType(typeof(ApiResponse<WalletTopUpStatusResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetTopUpStatus(Guid transactionId, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetWalletTopUpStatusQuery(transactionId, null), cancellationToken);
            return Success(result);
        }

        /// <summary>Same as above, looked up by the merchant_order_id Paymob puts in the browser's return URL.</summary>
        [HttpGet("top-up/by-order/{merchantOrderId:guid}")]
        [ProducesResponseType(typeof(ApiResponse<WalletTopUpStatusResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetTopUpStatusByOrder(Guid merchantOrderId, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetWalletTopUpStatusQuery(null, merchantOrderId), cancellationToken);
            return Success(result);
        }

        [HttpPost("pay-installment")]
        [Idempotent]
        [EnableRateLimiting(RateLimiting.PaymentInitiationPolicy)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> PayInstallment(
            PayInstallmentFromWalletCommand command,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(command, cancellationToken);
            return Success(result, "تم الدفع من المحفظة بنجاح.");
        }

        [HttpPost("withdraw")]
        [Idempotent]
        [ProducesResponseType(typeof(ApiResponse<Guid>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Withdraw(
            RequestWalletWithdrawalCommand command,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(command, cancellationToken);
            return Success(result, "تم إرسال طلب السحب - سيتم التحويل خلال يومي عمل.");
        }
    }

    public record SubmitInstaPayReferenceRequest(string ReferenceNumber);

    public record StartMobileWalletPaymentRequest(string PhoneNumber);
}
