namespace Gam3eya.Domain.Enums;

public enum CashPaymentRequestStatus
{
    /// <summary>
    /// Submitted by the member (or their active guarantor), waiting for an
    /// Owner/Manager/Collector to confirm the cash was actually received.
    /// No Payment exists yet and the targeted Installments are untouched.
    /// </summary>
    PendingConfirmation,

    /// <summary>
    /// Confirmed by an Owner/Manager/Collector - a real Payment (and its
    /// PaymentAllocations) has been created from this request, and the
    /// targeted Installments have been updated exactly as if
    /// CreatePaymentCommand had been called directly.
    /// </summary>
    Confirmed,

    /// <summary>
    /// Declined by an Owner/Manager/Collector - e.g. the cash never
    /// actually arrived, or the amount was wrong. No Payment was created.
    /// </summary>
    Rejected,

    /// <summary>
    /// Withdrawn by the member themselves before anyone acted on it - e.g.
    /// they made a mistake picking installments. No Payment was created.
    /// </summary>
    Cancelled
}
