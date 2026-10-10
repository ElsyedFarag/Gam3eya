using Gam3eya.Application.Features.Subscriptions.Dtos;

namespace Gam3eya.Application.Features.Subscriptions.Common
{
    public static class SubscriptionMappingExtensions
    {
        public static PlanResponse ToResponse(this Domain.Entities.Plan plan) => new(
            plan.Id,
            plan.Code,
            plan.Name,
            plan.Description,
            plan.MonthlyPrice,
            plan.YearlyPrice,
            plan.Currency.ToString(),
            plan.MaxActiveGroups,
            plan.MaxMembersPerGroup,
            plan.AllowOnlinePayments,
            plan.AllowExternalNotifications,
            plan.IsDefault);

        public static SubscriptionResponse ToResponse(this Domain.Entities.Subscription subscription, int activeGroupsCount) => new(
            subscription.Id,
            subscription.Plan.ToResponse(),
            subscription.Status.ToString(),
            subscription.BillingCycle.ToString(),
            subscription.CurrentPeriodStart,
            subscription.CurrentPeriodEnd,
            subscription.CanceledAt,
            activeGroupsCount);
    }
}
