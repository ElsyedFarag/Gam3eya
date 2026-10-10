namespace Gam3eya.Domain.Enums;

/// <summary>
/// Status of one PayoutGatewayTransaction row - distinct from PayoutStatus,
/// which reflects the Payout itself. A wallet disbursement (Vodafone Cash)
/// resolves synchronously per Paymob's Payouts API ("no time to get final
/// status - on the spot"), so Pending here should only ever be a brief
/// in-flight moment, not a long-lived state the way PaymentGatewayTransaction's
/// Pending is (that one waits for an async webhook).
/// </summary>
public enum PayoutGatewayTransactionStatus
{
    Pending,
    Succeeded,
    Failed,

    /// <summary>
    /// We genuinely don't know what happened - the HTTP call to Paymob
    /// timed out, threw, or returned something unparsable AFTER it may
    /// have already reached Paymob's servers. Never auto-retried and
    /// never treated as success or failure - see RequestPayoutCommandHandler.
    /// Needs a human to check Paymob's transaction inquiry before anyone
    /// tries again, since a blind retry risks paying the beneficiary twice.
    /// </summary>
    Unknown
}
