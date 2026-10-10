using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Subscriptions.Dtos
{
    public record SubscriptionResponse(
        Guid Id,
        PlanResponse Plan,
        string Status,
        string BillingCycle,
        DateTime CurrentPeriodStart,
        DateTime CurrentPeriodEnd,
        DateTime? CanceledAt,
        // Current usage against the plan's limits, so the frontend can
        // show "3 / 5 جمعيات نشطة" without a second round-trip.
        int ActiveGroupsCount);

    public record InitiateSubscriptionPaymentRequest(
        string PlanCode,
        BillingCycle BillingCycle);

    public record SubscriptionPaymentInitiationResponse(
        Guid TransactionId,
        string CheckoutUrl);

    public record SubscriptionTransactionStatusResponse(
        Guid TransactionId,
        string Status,
        string? FailureReason,
        Guid PlanId,
        string PlanName);
}
