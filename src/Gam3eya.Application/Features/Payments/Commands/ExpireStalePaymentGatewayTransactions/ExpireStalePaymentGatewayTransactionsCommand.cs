using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Payments.Commands.ExpireStalePaymentGatewayTransactions
{
    /// <summary>
    /// System-triggered sweep, not a user action - same shape as
    /// MarkOverdueInstallmentsCommand. A PaymentGatewayTransaction starts
    /// life as Pending (InitiateGatewayPaymentCommandHandler) and is only
    /// ever moved forward by HandlePaymobWebhookCommand when Paymob
    /// actually calls back - if the person just closes the checkout tab,
    /// changes their mind, or the network drops mid-checkout, nothing
    /// ever tells Paymob to send a webhook, so the row would otherwise
    /// sit Pending forever. That's not a functional bug (the member can
    /// simply start a new checkout attempt any time - Idempotency-Key
    /// only dedupes the *initiate* call itself, it doesn't block a
    /// second, later attempt), but it does mean the table accumulates
    /// orphaned rows with no way to distinguish "abandoned three weeks
    /// ago" from "checkout tab open right now" when looking at reports or
    /// GetGatewayTransactionStatusQuery results for old attempts.
    /// </summary>
    public record ExpireStalePaymentGatewayTransactionsCommand : IRequest<int>;

    public class ExpireStalePaymentGatewayTransactionsCommandHandler
        : IRequestHandler<ExpireStalePaymentGatewayTransactionsCommand, int>
    {
        // Generous on purpose: Paymob's own hosted checkout session
        // itself typically expires well before this, and legitimate
        // checkouts (entering card details, 3-D Secure redirects) rarely
        // take anywhere near an hour - this window exists to avoid ever
        // racing a webhook that's merely running a bit late, not to be a
        // tight timeout.
        private static readonly TimeSpan StaleAfter = TimeSpan.FromHours(1);

        // Wallet top-ups wait longer: a Fawry (kiosk) top-up is only paid
        // when the customer walks into an outlet with the reference number,
        // often the next day. (A late verified success still credits a
        // top-up that was already swept to Failed - see
        // HandlePaymobWebhookCommand - this just keeps the status honest.)
        private static readonly TimeSpan WalletTopUpStaleAfter = TimeSpan.FromHours(72);

        private readonly IUnitOfWork _unitOfWork;

        public ExpireStalePaymentGatewayTransactionsCommandHandler(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<int> Handle(
            ExpireStalePaymentGatewayTransactionsCommand request,
            CancellationToken cancellationToken)
        {
            var cutoff = DateTime.UtcNow - StaleAfter;
            var repo = _unitOfWork.Repository<Domain.Entities.PaymentGatewayTransaction>();

            var staleTransactions = await repo.Query()
                .Where(t => t.Status == PaymentGatewayTransactionStatus.Pending && t.CreatedAt < cutoff)
                .ToListAsync(cancellationToken);

            foreach (var transaction in staleTransactions)
            {
                transaction.Status = PaymentGatewayTransactionStatus.Failed;
                transaction.FailureReason = "انتهت مهلة إتمام عملية الدفع (لم يصل تأكيد من بوابة الدفع خلال ساعة).";
                repo.Update(transaction);
            }

            // Same abandoned-checkout problem, same fix - a
            // WalletTopUpTransaction (see InitiateWalletTopUpCommand)
            // goes through the identical "Pending until Paymob's webhook
            // calls back" lifecycle, so it needs the identical sweep.
            // Folded into this same command/sweep interval rather than
            // a whole separate background service for one more table.
            var walletRepo = _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>();

            var walletCutoff = DateTime.UtcNow - WalletTopUpStaleAfter;

            var staleWalletTransactions = await walletRepo.Query()
                .Where(t => t.Status == PaymentGatewayTransactionStatus.Pending && t.CreatedAt < walletCutoff)
                .ToListAsync(cancellationToken);

            foreach (var transaction in staleWalletTransactions)
            {
                transaction.Status = PaymentGatewayTransactionStatus.Failed;
                transaction.FailureReason = "انتهت مهلة إتمام عملية الشحن (لم يصل تأكيد من بوابة الدفع خلال 72 ساعة).";
                walletRepo.Update(transaction);
            }

            var totalStale = staleTransactions.Count + staleWalletTransactions.Count;

            if (totalStale > 0)
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return totalStale;
        }
    }
}
