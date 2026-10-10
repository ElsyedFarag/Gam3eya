using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Wallet.Common
{
    /// <summary>
    /// Every wallet balance change in the app goes through
    /// <see cref="ApplyAsync"/> - it's the one place the
    /// "never go negative" invariant is enforced and the one place that
    /// writes both the Wallet.Balance cache and its backing
    /// WalletTransaction ledger row together, so those two can never
    /// drift out of sync. Callers (InitiateWalletTopUp's webhook
    /// completion, PayInstallmentFromWalletCommand,
    /// RequestWalletWithdrawalCommand, ReviewWalletWithdrawalCommand's
    /// rejection refund) still own their own SaveChangesAsync - this
    /// only stages the two entities so they land in the same
    /// transaction as whatever else that caller is doing (e.g. also
    /// recording a Payment).
    /// </summary>
    public static class WalletLedger
    {
        public static async Task<Domain.Entities.Wallet> GetOrCreateAsync(
            IUnitOfWork unitOfWork,
            Guid userId,
            CancellationToken cancellationToken)
        {
            var wallet = await unitOfWork.Repository<Domain.Entities.Wallet>()
                .Query()
                .SingleOrDefaultAsync(w => w.UserId == userId, cancellationToken);

            if (wallet is not null)
            {
                return wallet;
            }

            wallet = new Domain.Entities.Wallet
            {
                UserId = userId,
                Balance = 0m,
            };

            await unitOfWork.Repository<Domain.Entities.Wallet>().AddAsync(wallet, cancellationToken);

            return wallet;
        }

        /// <summary>
        /// Applies one signed movement - positive to credit (TopUp,
        /// Refund), negative to debit (Withdrawal, InstallmentPayment).
        /// Throws <see cref="ConflictException"/> rather than letting the
        /// balance go negative; callers of a debit operation should
        /// treat that exception as "insufficient balance", not a
        /// generic failure.
        ///
        /// Call it at most once per unit of work (per SaveChangesAsync) for
        /// a given user: a wallet created by GetOrCreateAsync isn't
        /// visible to a second database query until it has been saved.
        /// </summary>
        public static async Task<WalletTransaction> ApplyAsync(
            IUnitOfWork unitOfWork,
            Guid userId,
            WalletTransactionType type,
            decimal signedAmount,
            string description,
            Guid? referenceId,
            CancellationToken cancellationToken)
        {
            var wallet = await GetOrCreateAsync(unitOfWork, userId, cancellationToken);

            var newBalance = wallet.Balance + signedAmount;

            if (newBalance < 0)
            {
                throw new ConflictException("رصيد المحفظة غير كافٍ لإتمام هذه العملية.");
            }

            // Deliberately NO Repository<Wallet>().Update(wallet) here.
            // GetOrCreateAsync always hands back a *tracked* wallet - either
            // the existing row (Unchanged) or a brand-new one that's only
            // been AddAsync'd (Added) - so EF's change tracking already
            // picks up this Balance assignment on its own. Calling
            // DbSet.Update() on the Added (first-ever top-up) wallet would
            // flip it from Added to Modified: SaveChanges then issues an
            // UPDATE for a row that doesn't exist yet, gets 0 rows back and
            // throws DbUpdateConcurrencyException - which is exactly how a
            // user's very first successful Paymob top-up used to be lost
            // (and since this is the only place a Wallet row is ever
            // created, no wallet could ever come into existence at all).
            wallet.Balance = newBalance;

            var entry = new WalletTransaction
            {
                // Assigned up front (rather than left for EF to generate at
                // AddAsync) so callers can rely on entry.Id right away - e.g.
                // the top-up webhook stores it in
                // WalletTopUpTransaction.WalletTransactionId within the
                // *same* SaveChangesAsync as the credit itself.
                Id = Guid.NewGuid(),
                UserId = userId,
                Type = type,
                Amount = signedAmount,
                BalanceAfter = newBalance,
                Description = description,
                ReferenceId = referenceId,
            };

            await unitOfWork.Repository<WalletTransaction>().AddAsync(entry, cancellationToken);

            return entry;
        }
    }
}
