using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// Tracks one subscription checkout attempt end to end - the subscription
/// equivalent of <see cref="PaymentGatewayTransaction"/>. A Subscription's
/// PlanId/period is only ever updated once Paymob's webhook confirms the
/// money was actually captured (see HandlePaymobWebhookCommand); this row
/// is what lets that confirmation, arriving later on a separate
/// unauthenticated request, be matched back to the user/plan/cycle it was
/// for, and processed at most once even if the provider re-delivers the
/// same webhook.
/// </summary>
public class SubscriptionPaymentTransaction : BaseAuditableEntity
{
    public Guid UserId { get; set; }
    public Guid PlanId { get; set; }
    public BillingCycle BillingCycle { get; set; }

    /// <summary>The amount quoted at checkout time (Plan.MonthlyPrice/YearlyPrice
    /// as of that moment) - kept here so a later Plan price change never
    /// retroactively changes what an already-initiated checkout charges.</summary>
    public decimal Amount { get; set; }

    public PaymentGatewayProvider Provider { get; set; } = PaymentGatewayProvider.Paymob;
    public PaymentGatewayTransactionStatus Status { get; set; } = PaymentGatewayTransactionStatus.Pending;

    /// <summary>Our own correlation id, sent to the provider as the order
    /// reference and echoed back unchanged in its webhook - shares the
    /// same Paymob webhook endpoint as group-contribution payments, so
    /// this and PaymentGatewayTransaction.MerchantOrderId are both
    /// globally unique Guids the handler can tell apart by which table
    /// actually contains a match.</summary>
    public Guid MerchantOrderId { get; set; }

    public string? ProviderTransactionId { get; set; }
    public string? FailureReason { get; set; }

    public ApplicationUser User { get; set; } = null!;
    public Plan Plan { get; set; } = null!;

    /// <summary>Concurrency token - guards against the provider webhook
    /// arriving twice at almost the same instant.</summary>
    public byte[] RowVersion { get; set; } = null!;
}
