namespace Gam3eya.Domain.Enums;

public enum PayoutStatus
{
    Pending,
    Paid,
    Cancelled,

    /// <summary>
    /// A beneficiary-initiated Vodafone Cash disbursement attempt came
    /// back from Paymob as a definite failure (e.g. the wallet number
    /// isn't subscribed to the service, or a validation error) - the
    /// merchant's budget was never actually charged for a failure like
    /// this, so it's always safe to retry. Distinct from staying
    /// Pending so the beneficiary/manager can actually see "this was
    /// attempted and rejected" instead of it looking identical to
    /// "never attempted". See RequestPayoutCommandHandler.
    /// </summary>
    Failed
}
