namespace Gam3eya.Domain.Enums;

public enum PaymentGatewayTransactionStatus
{
    /// <summary>Intention created, waiting for the customer to pay or for the provider's callback.</summary>
    Pending,

    /// <summary>Provider confirmed success and a Payment was recorded from it.</summary>
    Completed,

    /// <summary>Provider confirmed the transaction failed/was declined - no Payment was created.</summary>
    Failed,

    /// <summary>
    /// Only for manual InstaPay wallet top-ups: the member sent the transfer's
    /// reference number and is waiting for an admin to verify it. Never used
    /// by Paymob-backed transactions. Stored as text, so no migration.
    /// </summary>
    UnderReview
}
