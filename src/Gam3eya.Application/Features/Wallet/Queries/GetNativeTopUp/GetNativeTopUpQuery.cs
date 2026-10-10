using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Application.Features.Wallet.Dtos;
using Gam3eya.Contracts.Options;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Gam3eya.Application.Features.Wallet.Queries.GetNativeTopUp
{
    public record GetNativeTopUpQuery(Guid TransactionId) : IRequest<NativeTopUpResponse>;

    /// <summary>State of one in-app mobile-wallet / Fawry top-up (owner only; anyone else's is a 404).</summary>
    public class GetNativeTopUpQueryHandler : IRequestHandler<GetNativeTopUpQuery, NativeTopUpResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly PaymobOptions _paymob;

        public GetNativeTopUpQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IOptions<PaymobOptions> paymob)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _paymob = paymob.Value;
        }

        public async Task<NativeTopUpResponse> Handle(GetNativeTopUpQuery request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var t = await _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>()
                .Query()
                .AsNoTracking()
                .Where(x => x.Id == request.TransactionId
                    && x.UserId == userId
                    && (x.Provider == PaymentGatewayProvider.PaymobWallet || x.Provider == PaymentGatewayProvider.PaymobKiosk))
                .Select(x => new { x.Id, x.Provider, x.Amount, x.Status, x.ProviderTransactionId, x.FailureReason, x.CreatedAt })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException("WalletTopUpTransaction", request.TransactionId);

            return new NativeTopUpResponse(
                t.Id,
                t.Provider == PaymentGatewayProvider.PaymobWallet ? "MobileWallet" : "Fawry",
                t.Amount,
                _paymob.Currency,
                t.Status.ToString(),
                NativeTopUpMarkers.Stage(t.Status, t.ProviderTransactionId),
                t.Status == PaymentGatewayTransactionStatus.Pending ? NativeTopUpMarkers.ReadFawryReference(t.ProviderTransactionId) : null,
                t.Status == PaymentGatewayTransactionStatus.Failed ? t.FailureReason : null,
                t.CreatedAt);
        }
    }
}
