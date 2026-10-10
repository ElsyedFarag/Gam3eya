using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Application.Features.Wallet.Dtos;
using Gam3eya.Contracts.Options;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Gam3eya.Application.Features.Wallet.Queries.GetInstaPayTopUp
{
    public record GetInstaPayTopUpQuery(Guid TransactionId) : IRequest<InstaPayTopUpResponse>;

    /// <summary>
    /// Everything the in-app InstaPay screen needs: the amount to transfer, who to
    /// pay, and where the request stands. Owner-only - someone else's top-up is a 404.
    /// </summary>
    public class GetInstaPayTopUpQueryHandler : IRequestHandler<GetInstaPayTopUpQuery, InstaPayTopUpResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly InstaPaySettings _instaPay;
        private readonly PaymobOptions _paymob;

        public GetInstaPayTopUpQueryHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IOptions<InstaPaySettings> instaPay,
            IOptions<PaymobOptions> paymob)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _instaPay = instaPay.Value;
            _paymob = paymob.Value;
        }

        public async Task<InstaPayTopUpResponse> Handle(GetInstaPayTopUpQuery request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var t = await _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>()
                .Query()
                .AsNoTracking()
                .Where(x => x.Id == request.TransactionId && x.UserId == userId && x.Provider == PaymentGatewayProvider.InstaPay)
                .Select(x => new { x.Id, x.Amount, x.Status, x.ProviderTransactionId, x.FailureReason, x.CreatedAt })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException("WalletTopUpTransaction", request.TransactionId);

            // Only an https link is ever handed to the browser as a clickable href.
            var payUrl = Uri.TryCreate(_instaPay.PayUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
                ? uri.ToString()
                : null;

            return new InstaPayTopUpResponse(
                t.Id,
                t.Amount,
                _paymob.Currency,
                t.Status.ToString(),
                InstaPayReference.FromStorage(t.ProviderTransactionId),
                t.Status == PaymentGatewayTransactionStatus.Failed ? t.FailureReason : null,
                new InstaPayReceiverResponse(_instaPay.ReceiverName, _instaPay.ReceiverAddress, payUrl),
                t.CreatedAt);
        }
    }
}
