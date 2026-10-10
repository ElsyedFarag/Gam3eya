using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// Tracks one online-payment attempt end to end, from the moment a member
/// asks to pay through a gateway (Paymob today) to the moment the
/// provider's webhook confirms success/failure. A real <see cref="Payment"/>
/// is only ever created once the provider actually confirms the money was
/// captured - this row is what lets that confirmation, arriving later on a
/// completely separate unauthenticated request, be matched back to the
/// member/installments it was for, and processed at most once even if the
/// provider re-delivers the same webhook.
/// </summary>
public class PaymentGatewayTransaction : BaseAuditableEntity
{
    public Guid GroupId { get; set; }
    public Guid GroupMemberId { get; set; }

    /// <summary>The user who started the checkout - who a failure/success notification goes to.</summary>
    public Guid InitiatedByUserId { get; set; }

    /// <summary>The amount the customer was asked to pay - the provider's own record of "how much" is authoritative once completed, but this is what we quoted before redirecting them.</summary>
    public decimal Amount { get; set; }

    public PaymentGatewayProvider Provider { get; set; } = PaymentGatewayProvider.Paymob;
    public PaymentGatewayTransactionStatus Status { get; set; } = PaymentGatewayTransactionStatus.Pending;

    /// <summary>
    /// Our own correlation id, sent to the provider as the order reference
    /// and echoed back unchanged in its webhook - this is how the webhook
    /// (which carries no session/JWT) is matched back to this row. Not the
    /// provider's own transaction/order id.
    /// </summary>
    public Guid MerchantOrderId { get; set; }

    /// <summary>Provider's own transaction id, filled in once a webhook is processed - our reference number on the resulting Payment.</summary>
    public string? ProviderTransactionId { get; set; }

    /// <summary>
    /// JSON-serialized <c>List&lt;PaymentAllocationRequestItem&gt;</c> -
    /// the installment split the member chose at checkout time, replayed
    /// when the webhook confirms success so the resulting Payment is
    /// allocated exactly as intended.
    /// </summary>
    public string AllocationsJson { get; set; } = "[]";

    /// <summary>Set once Status becomes Completed - the Payment this transaction produced.</summary>
    public Guid? PaymentId { get; set; }

    public string? FailureReason { get; set; }

    public Group Group { get; set; } = null!;
    public GroupMember GroupMember { get; set; } = null!;
    public Payment? Payment { get; set; }

    /// <summary>
    /// Concurrency token - guards against the (rare, but possible with
    /// unreliable delivery) provider webhook arriving twice at almost the
    /// same instant from processing twice concurrently.
    /// </summary>
    public byte[] RowVersion { get; set; } = null!;
}
