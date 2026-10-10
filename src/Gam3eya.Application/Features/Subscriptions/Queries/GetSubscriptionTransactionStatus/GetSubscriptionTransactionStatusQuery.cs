using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Subscriptions.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Subscriptions.Queries.GetSubscriptionTransactionStatus
{
    public record GetSubscriptionTransactionStatusQuery(Guid MerchantOrderId)
        : IRequest<SubscriptionTransactionStatusResponse>;

    /// <summary>
    /// Backs the frontend's post-checkout landing page for subscription
    /// payments, same trust model as GetGatewayTransactionStatusQuery:
    /// nothing from the redirect URL is trusted except the order id used
    /// to look up our own DB row, whose Status was set exclusively by the
    /// webhook after verifying Paymob's HMAC server-to-server.
    /// </summary>
    public class GetSubscriptionTransactionStatusQueryHandler
        : IRequestHandler<GetSubscriptionTransactionStatusQuery, SubscriptionTransactionStatusResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetSubscriptionTransactionStatusQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<SubscriptionTransactionStatusResponse> Handle(
            GetSubscriptionTransactionStatusQuery request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var transaction = await _unitOfWork.Repository<Domain.Entities.SubscriptionPaymentTransaction>()
                .Query().AsNoTracking()
                .Include(t => t.Plan)
                .FirstOrDefaultAsync(t => t.MerchantOrderId == request.MerchantOrderId, cancellationToken)
                ?? throw new NotFoundException("SubscriptionPaymentTransaction", request.MerchantOrderId);

            if (transaction.UserId != userId)
            {
                // Hide existence from anyone but the person who started
                // the checkout - same IDOR-protection approach used
                // across the app.
                throw new NotFoundException("SubscriptionPaymentTransaction", request.MerchantOrderId);
            }

            return new SubscriptionTransactionStatusResponse(
                transaction.Id,
                transaction.Status.ToString(),
                transaction.FailureReason,
                transaction.PlanId,
                transaction.Plan.Name);
        }
    }
}
