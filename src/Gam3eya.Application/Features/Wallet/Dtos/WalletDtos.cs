namespace Gam3eya.Application.Features.Wallet.Dtos
{
    /// <summary>
    /// A withdrawal debits the wallet the moment it is requested (see
    /// RequestWalletWithdrawalCommand) and is only refunded if an admin
    /// rejects it, so the money of a still-Pending request is no longer in
    /// <see cref="Balance"/> but hasn't left the member yet either:
    ///
    ///   Balance         = available now (what can be spent or withdrawn)
    ///   ReservedBalance = sum of the member's Pending withdrawal requests
    ///   TotalBalance    = Balance + ReservedBalance
    ///
    /// Balance keeps its old meaning, so existing consumers (e.g. the
    /// pay-installment modal) are unaffected.
    /// </summary>
    public record MyWalletResponse(
        decimal Balance,
        string Currency,
        decimal ReservedBalance,
        decimal TotalBalance,
        int PendingWithdrawalsCount,
        WalletLifetimeTotals Totals);

    /// <summary>All-time sums, all positive numbers, for the wallet summary strip.</summary>
    public record WalletLifetimeTotals(
        decimal TopUps,
        decimal PayoutCredits,
        decimal InstallmentPayments,
        decimal Withdrawn);

    /// <summary>
    /// A top-up method this server can currently offer. IsDeferred = paid later, away from the
    /// browser (Fawry). Flow = "PaymobCheckout" (redirect to Paymob) or "InstaPayTransfer"
    /// (manual transfer confirmed with a reference number, on an in-app screen).
    /// </summary>
    public record WalletTopUpMethodResponse(string Method, bool IsDeferred, string Flow);

    public record InstaPayReceiverResponse(string Name, string Address, string? PayUrl);

    /// <summary>
    /// One manual InstaPay top-up as the member sees it. Status: Pending = still to
    /// transfer / enter the reference, UnderReview = reference sent, waiting for an
    /// admin, Completed = credited, Failed = rejected/expired (see RejectionReason).
    /// </summary>
    public record InstaPayTopUpResponse(
        Guid TransactionId,
        decimal Amount,
        string Currency,
        string Status,
        string? ReferenceNumber,
        string? RejectionReason,
        InstaPayReceiverResponse Receiver,
        DateTime CreatedAt);

    /// <summary>
    /// A top-up the member still has to finish (or is waiting on), whatever the method:
    /// Method = InstaPay | MobileWallet | Fawry. Stage = AwaitingTransfer | UnderReview (InstaPay)
    /// or AwaitingStart | Starting | AwaitingPayment (wallet / Fawry).
    /// </summary>
    public record OpenTopUpListItem(Guid TransactionId, string Method, decimal Amount, string Stage, DateTime CreatedAt);

    /// <summary>
    /// The in-app mobile-wallet / Fawry top-up screens. Stage: AwaitingStart (nothing requested
    /// yet) | Starting | AwaitingPayment (SMS link sent / Fawry code issued) | Completed | Failed.
    /// FawryReference is only set for a Fawry top-up that is still awaiting payment.
    /// </summary>
    public record NativeTopUpResponse(
        Guid TransactionId,
        string Method,
        decimal Amount,
        string Currency,
        string Status,
        string Stage,
        string? FawryReference,
        string? FailureReason,
        DateTime CreatedAt);

    public record MobileWalletPaymentResponse(string? RedirectUrl);

    public record FawryReferenceResponse(string Reference);

    public record AdminInstaPayTopUpListItem(
        Guid Id,
        Guid UserId,
        string UserFullName,
        string UserEmail,
        decimal Amount,
        string? ReferenceNumber,
        string Status,
        string? FailureReason,
        DateTime CreatedAt,
        DateTime? ReviewedAt);

    public record MyWalletWithdrawalResponse(
        Guid Id,
        decimal Amount,
        string Method,
        string Destination,
        string Status,
        string? RejectionReason,
        DateTime CreatedAt,
        DateTime? ReviewedAt);

    public record WalletTransactionResponse(
        Guid Id,
        string Type,
        decimal Amount,
        decimal BalanceAfter,
        string Description,
        DateTime CreatedAt);

    /// <summary>
    /// The DB-backed outcome of one wallet top-up checkout. Status is the
    /// PaymentGatewayTransactionStatus name (Pending / Completed / Failed)
    /// and only ever reflects what a verified Paymob callback set.
    /// </summary>
    public record WalletTopUpStatusResponse(
        Guid TransactionId,
        Guid MerchantOrderId,
        string Status,
        decimal Amount,
        string Currency,
        string? FailureReason,
        DateTime CreatedAt);

    public record AdminWalletWithdrawalListItem(
        Guid Id,
        Guid UserId,
        string UserFullName,
        string UserEmail,
        decimal Amount,
        string Method,
        string Destination,
        string Status,
        DateTime CreatedAt);
}
