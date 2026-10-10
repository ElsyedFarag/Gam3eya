using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Payouts.Common
{
    /// <summary>
    /// The one place a Payout is actually settled - shared by
    /// PayPayoutCommandHandler (a manager acting on a beneficiary's
    /// behalf) and RequestPayoutCommandHandler (a beneficiary claiming
    /// their own), so the two paths can never disagree about what "paid"
    /// means. Every payout settles the same way now: credited straight
    /// into the beneficiary's in-system wallet
    /// (WalletTransactionType.PayoutCredit) - no external gateway call,
    /// no payment-method choice. Cashing out to a real bank/mobile
    /// wallet/PayPal/Instapay account is already what
    /// RequestWalletWithdrawalCommand exists for; having a second place
    /// that could also move real money out for the same balance would
    /// mean the two could disagree about how much has actually left the
    /// system.
    /// </summary>
    public static class PayoutWalletCredit
    {
        public static async Task SettleAsync(
            IUnitOfWork unitOfWork,
            Domain.Entities.Payout payout,
            Guid beneficiaryUserId,
            Guid recordedByUserId,
            string walletTransactionDescription,
            string? notes,
            DateTime? payoutDate,
            CancellationToken cancellationToken)
        {
            payout.Status = PayoutStatus.Paid;
            payout.PayoutDate = payoutDate ?? DateTime.UtcNow;
            payout.PaymentMethod = PaymentMethod.Wallet;
            // No external reference/wallet number applies anymore - both
            // used to describe an off-system transfer that no longer
            // happens here.
            payout.ReferenceNumber = null;
            payout.RecipientWalletNumber = null;
            payout.Notes = notes;
            payout.RecordedByUserId = recordedByUserId;

            unitOfWork.Repository<Domain.Entities.Payout>().Update(payout);

            // Same SaveChangesAsync as the caller's (neither handler
            // calls it here) - the payout's own row and the wallet credit
            // land in one DB transaction, so there's no window where one
            // exists without the other.
            await WalletLedger.ApplyAsync(
                unitOfWork,
                beneficiaryUserId,
                WalletTransactionType.PayoutCredit,
                payout.Amount,
                walletTransactionDescription,
                referenceId: payout.Id,
                cancellationToken);
        }
    }
}
