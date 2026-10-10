using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// Tracks one wallet top-up checkout attempt end to end - the wallet
/// equivalent of PaymentGatewayTransaction/SubscriptionPaymentTransaction,
/// same reasoning: a WalletTransaction (TopUp) is only ever created once
/// Paymob's webhook confirms the money was actually captured (see
/// HandlePaymobWebhookCommand's wallet branch), and this row is what
/// lets that confirmation - arriving later, unauthenticated - be matched
/// back to the user it was for.
/// </summary>
public class WalletTopUpTransaction : BaseAuditableEntity
{
    public Guid UserId { get; set; }

    public decimal Amount { get; set; }

    public PaymentGatewayProvider Provider { get; set; } = PaymentGatewayProvider.Paymob;
    public PaymentGatewayTransactionStatus Status { get; set; } = PaymentGatewayTransactionStatus.Pending;

    /// <summary>Same role as PaymentGatewayTransaction.MerchantOrderId - globally unique across every transaction table sharing Paymob's one webhook endpoint.</summary>
    public Guid MerchantOrderId { get; set; }

    public string? ProviderTransactionId { get; set; }
    public string? FailureReason { get; set; }

    /// <summary>Set once Status becomes Completed - the WalletTransaction this produced.</summary>
    public Guid? WalletTransactionId { get; set; }

    public ApplicationUser User { get; set; } = null!;

    /// <summary>Concurrency token - guards against the provider webhook arriving twice at almost the same instant.</summary>
    public byte[] RowVersion { get; set; } = null!;
}
