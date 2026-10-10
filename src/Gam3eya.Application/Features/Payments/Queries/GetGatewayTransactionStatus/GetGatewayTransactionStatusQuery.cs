using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Payments.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Payments.Queries.GetGatewayTransactionStatus
{
    public record GetGatewayTransactionStatusQuery(Guid MerchantOrderId) : IRequest<GatewayTransactionStatusResponse>;

    public record GatewayTransactionStatusResponse(
        string Status,
        Guid? PaymentId,
        string? FailureReason,
        decimal Amount);

    /// <summary>
    /// Backs the frontend's post-checkout redirect page
    /// (/payments/gateway/result). Deliberately does NOT trust anything
    /// in the URL Paymob redirected the browser to (query params on a
    /// redirect are just as visible/editable to the person as any other
    /// URL) - the only thing read from that page is the MerchantOrderId,
    /// used purely to look up *our own* database row, whose Status was
    /// set exclusively by HandlePaymobWebhookCommand after independently
    /// verifying Paymob's HMAC server-to-server. A person editing
    /// "?success=true" in their address bar has no way to change what
    /// this endpoint reports.
    /// </summary>
    public class GetGatewayTransactionStatusQueryHandler
        : IRequestHandler<GetGatewayTransactionStatusQuery, GatewayTransactionStatusResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGatewayTransactionStatusQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GatewayTransactionStatusResponse> Handle(
            GetGatewayTransactionStatusQuery request,
            CancellationToken cancellationToken)
        {
            var transaction = await _unitOfWork.Repository<Domain.Entities.PaymentGatewayTransaction>()
                .Query().AsNoTracking()
                .FirstOrDefaultAsync(t => t.MerchantOrderId == request.MerchantOrderId, cancellationToken)
                ?? throw new NotFoundException("PaymentGatewayTransaction", request.MerchantOrderId);

            if (!GroupAuthorizationGuard.IsGlobalAdmin(_currentUser))
            {
                var userId = _currentUser.UserId
                    ?? throw new UnauthorizedAccessException("Authentication is required.");

                // Same "who's allowed to see this" shape as
                // InitiateGatewayPaymentCommandHandler.EnsureCanInitiateAsync:
                // the person who started the checkout, or anyone who could
                // have recorded a manual payment for that member anyway.
                if (transaction.InitiatedByUserId != userId)
                {
                    await PaymentAuthorizationGuard.EnsureCanRecordForMemberAsync(
                        _unitOfWork, _currentUser, transaction.GroupId, transaction.GroupMemberId, cancellationToken);
                }
            }

            return new GatewayTransactionStatusResponse(
                transaction.Status.ToString(),
                transaction.PaymentId,
                transaction.FailureReason,
                transaction.Amount);
        }
    }
}
