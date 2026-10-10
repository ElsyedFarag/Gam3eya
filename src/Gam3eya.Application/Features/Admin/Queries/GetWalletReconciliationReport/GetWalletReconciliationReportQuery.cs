using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Group.Common;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Admin.Queries.GetWalletReconciliationReport
{
    public record GetWalletReconciliationReportQuery : MediatR.IRequest<WalletReconciliationReport>;

    /// <summary>
    /// One row per wallet whose cached <see cref="Domain.Entities.Wallet.Balance"/>
    /// does not equal the sum of its own <see cref="Domain.Entities.WalletTransaction"/>
    /// ledger rows. In a correctly-operating system this list is always
    /// empty - every write to Balance happens in the very same
    /// SaveChangesAsync call that also writes the WalletTransaction row
    /// that explains it (see WalletLedger.ApplyAsync, the one and only
    /// place either is ever written) - so a non-empty result here means
    /// something bypassed that path (a manual DB edit, a bug, or a
    /// migration that touched Balance directly) rather than a normal
    /// operational condition, and should be investigated rather than
    /// "fixed" by blindly trusting either side.
    /// </summary>
    public record WalletMismatch(
        Guid UserId,
        decimal WalletBalance,
        decimal LedgerSum,
        decimal Difference);

    public record WalletReconciliationReport(
        int WalletsChecked,
        IReadOnlyList<WalletMismatch> Mismatches);

    public class GetWalletReconciliationReportQueryHandler
        : MediatR.IRequestHandler<GetWalletReconciliationReportQuery, WalletReconciliationReport>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetWalletReconciliationReportQueryHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<WalletReconciliationReport> Handle(
            GetWalletReconciliationReportQuery request,
            CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.WalletReconcile))
            {
                throw new UnauthorizedAccessException(
                    "Wallet reconciliation is restricted to administrators.");
            }

            var wallets = await _unitOfWork.Repository<Domain.Entities.Wallet>()
                .Query()
                .AsNoTracking()
                .Select(w => new { w.UserId, w.Balance })
                .ToListAsync(cancellationToken);

            // Summed in the database, grouped by UserId, rather than
            // pulling every WalletTransaction row into memory - a wallet
            // with years of history could otherwise mean loading tens of
            // thousands of rows just to add them up.
            var ledgerSums = await _unitOfWork.Repository<Domain.Entities.WalletTransaction>()
                .Query()
                .AsNoTracking()
                .GroupBy(t => t.UserId)
                .Select(g => new { UserId = g.Key, Sum = g.Sum(t => t.Amount) })
                .ToDictionaryAsync(x => x.UserId, x => x.Sum, cancellationToken);

            var mismatches = new List<WalletMismatch>();

            foreach (var wallet in wallets)
            {
                var ledgerSum = ledgerSums.TryGetValue(wallet.UserId, out var sum) ? sum : 0m;

                if (wallet.Balance != ledgerSum)
                {
                    mismatches.Add(new WalletMismatch(
                        wallet.UserId,
                        wallet.Balance,
                        ledgerSum,
                        wallet.Balance - ledgerSum));
                }
            }

            return new WalletReconciliationReport(wallets.Count, mismatches);
        }
    }
}
