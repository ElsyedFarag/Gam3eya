using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Application.Features.Wallet.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Wallet.Queries.GetMyOpenTopUps
{
    /// <summary>
    /// The caller's unfinished top-ups that have their own in-app screen (manual InstaPay,
    /// mobile-wallet SMS, Fawry code), newest first - so leaving a screen never loses a request.
    /// Card top-ups are not listed: they live on Paymob's page.
    /// </summary>
    public record GetMyOpenTopUpsQuery : IRequest<IReadOnlyList<OpenTopUpListItem>>;

    public class GetMyOpenTopUpsQueryHandler : IRequestHandler<GetMyOpenTopUpsQuery, IReadOnlyList<OpenTopUpListItem>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMyOpenTopUpsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<IReadOnlyList<OpenTopUpListItem>> Handle(GetMyOpenTopUpsQuery request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var rows = await _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>()
                .Query()
                .AsNoTracking()
                .Where(t => t.UserId == userId
                    && (t.Provider == PaymentGatewayProvider.InstaPay
                        || t.Provider == PaymentGatewayProvider.PaymobWallet
                        || t.Provider == PaymentGatewayProvider.PaymobKiosk)
                    && (t.Status == PaymentGatewayTransactionStatus.Pending
                        || t.Status == PaymentGatewayTransactionStatus.UnderReview))
                .OrderByDescending(t => t.CreatedAt)
                .Take(10)
                .Select(t => new { t.Id, t.Provider, t.Amount, t.Status, t.ProviderTransactionId, t.CreatedAt })
                .ToListAsync(cancellationToken);

            return rows
                .Select(r => new OpenTopUpListItem(
                    r.Id,
                    r.Provider switch
                    {
                        PaymentGatewayProvider.InstaPay => "InstaPay",
                        PaymentGatewayProvider.PaymobWallet => "MobileWallet",
                        _ => "Fawry",
                    },
                    r.Amount,
                    r.Provider == PaymentGatewayProvider.InstaPay
                        ? (r.Status == PaymentGatewayTransactionStatus.UnderReview ? "UnderReview" : "AwaitingTransfer")
                        : NativeTopUpMarkers.Stage(r.Status, r.ProviderTransactionId),
                    r.CreatedAt))
                .ToList();
        }
    }
}
