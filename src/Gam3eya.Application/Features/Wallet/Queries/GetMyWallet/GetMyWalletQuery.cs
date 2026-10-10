using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Wallet.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Wallet.Queries.GetMyWallet
{
    public record GetMyWalletQuery : IRequest<MyWalletResponse>;

    public class GetMyWalletQueryHandler : IRequestHandler<GetMyWalletQuery, MyWalletResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMyWalletQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<MyWalletResponse> Handle(GetMyWalletQuery request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            // No wallet row yet (never topped up/paid/withdrawn) reads as
            // a plain zero balance - GetOrCreateAsync isn't used here
            // since a read should never have the side effect of creating
            // a row; that only happens the first time an actual
            // transaction needs one (see WalletLedger.ApplyAsync).
            var wallet = await _unitOfWork.Repository<Domain.Entities.Wallet>()
                .Query().AsNoTracking()
                .Where(w => w.UserId == userId)
                .Select(w => new { w.Balance, w.Currency })
                .FirstOrDefaultAsync(cancellationToken);

            var available = wallet?.Balance ?? 0m;
            var currency = wallet?.Currency ?? "EGP";

            // One grouped query each (not one per figure). Sequential on
            // purpose: they share one DbContext.
            var movements = await _unitOfWork.Repository<Domain.Entities.WalletTransaction>()
                .Query().AsNoTracking()
                .Where(t => t.UserId == userId)
                .GroupBy(t => t.Type)
                .Select(g => new { Type = g.Key, Total = g.Sum(t => t.Amount) })
                .ToListAsync(cancellationToken);

            var withdrawals = await _unitOfWork.Repository<Domain.Entities.WalletWithdrawalRequest>()
                .Query().AsNoTracking()
                .Where(w => w.UserId == userId)
                .GroupBy(w => w.Status)
                .Select(g => new { Status = g.Key, Count = g.Count(), Total = g.Sum(w => w.Amount) })
                .ToListAsync(cancellationToken);

            decimal MovementTotal(WalletTransactionType type) =>
                movements.Where(m => m.Type == type).Sum(m => m.Total);

            var pending = withdrawals.FirstOrDefault(w => w.Status == WalletWithdrawalStatus.Pending);
            var reserved = pending?.Total ?? 0m;

            var totals = new WalletLifetimeTotals(
                TopUps: MovementTotal(WalletTransactionType.TopUp),
                PayoutCredits: MovementTotal(WalletTransactionType.PayoutCredit),
                // Debits are stored as negative amounts; the summary shows magnitudes.
                InstallmentPayments: Math.Abs(MovementTotal(WalletTransactionType.InstallmentPayment)),
                // Only requests an admin actually paid out - not Pending (still
                // reserved) and not Rejected (refunded to the wallet).
                Withdrawn: withdrawals
                    .Where(w => w.Status == WalletWithdrawalStatus.Completed)
                    .Sum(w => w.Total));

            return new MyWalletResponse(
                Balance: available,
                Currency: currency,
                ReservedBalance: reserved,
                TotalBalance: available + reserved,
                PendingWithdrawalsCount: pending?.Count ?? 0,
                Totals: totals);
        }
    }
}
