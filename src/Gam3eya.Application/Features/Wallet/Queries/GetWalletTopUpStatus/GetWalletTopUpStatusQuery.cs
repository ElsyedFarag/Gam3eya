using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Wallet.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Wallet.Queries.GetWalletTopUpStatus
{
    /// <summary>
    /// Exactly one of the two ids is set: TransactionId (what
    /// POST /wallet/top-up returned) or MerchantOrderId (what Paymob puts
    /// in the return URL as merchant_order_id).
    /// </summary>
    public record GetWalletTopUpStatusQuery(Guid? TransactionId, Guid? MerchantOrderId)
        : IRequest<WalletTopUpStatusResponse>;

    /// <summary>
    /// Backs WalletPage's "verifying your payment" state after the browser
    /// comes back from Paymob. Read-only and scoped to the caller: a
    /// top-up that belongs to someone else is reported as not found, the
    /// same as one that doesn't exist. Nothing in the return URL is
    /// trusted - the id is only used to find OUR row, whose Status was set
    /// solely by a verified Paymob callback (HandlePaymobWebhookCommand).
    /// </summary>
    public class GetWalletTopUpStatusQueryHandler
        : IRequestHandler<GetWalletTopUpStatusQuery, WalletTopUpStatusResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetWalletTopUpStatusQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<WalletTopUpStatusResponse> Handle(
            GetWalletTopUpStatusQuery request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var transactionId = request.TransactionId;
            var merchantOrderId = request.MerchantOrderId;

            if (transactionId is null && merchantOrderId is null)
            {
                throw new NotFoundException("WalletTopUpTransaction", "(no id supplied)");
            }

            var query = _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>()
                .Query()
                .AsNoTracking()
                .Where(t => t.UserId == userId);

            query = transactionId is not null
                ? query.Where(t => t.Id == transactionId.Value)
                : query.Where(t => t.MerchantOrderId == merchantOrderId!.Value);

            var result = await query
                .Select(t => new
                {
                    t.Id,
                    t.MerchantOrderId,
                    t.Status,
                    t.Amount,
                    t.FailureReason,
                    t.CreatedAt,
                })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException("WalletTopUpTransaction", transactionId ?? merchantOrderId!.Value);

            return new WalletTopUpStatusResponse(
                result.Id,
                result.MerchantOrderId,
                result.Status.ToString(),
                result.Amount,
                "EGP",
                result.FailureReason,
                result.CreatedAt);
        }
    }
}
