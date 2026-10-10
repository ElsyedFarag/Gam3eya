using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Admin.Dtos
{
    /// <summary>
    /// A single named currency amount - used for the estimated-revenue
    /// breakdown, kept separate from <see cref="AdminCurrencyTotals"/>
    /// (which is shaped for the collected/outstanding/payouts triplet on
    /// the main dashboard, not a single figure).
    /// </summary>
    public record AdminCurrencyAmount(string Currency, decimal Amount);

    public record AdminPlanListItem(
        Guid Id,
        string Code,
        string Name,
        string? Description,
        decimal MonthlyPrice,
        decimal YearlyPrice,
        string Currency,
        int? MaxActiveGroups,
        int? MaxMembersPerGroup,
        bool AllowOnlinePayments,
        bool AllowExternalNotifications,
        bool IsDefault,
        bool IsActive,
        int SortOrder,
        int ActiveSubscribersCount);

    /// <summary>
    /// <see cref="Domain.Enums.Currency"/> is only enum-serializable when
    /// bound from a route/body param through the normal ASP.NET model
    /// binder (as opposed to a query string), so Create/Update plan
    /// requests take it as a normal property here rather than needing a
    /// separate query-parameters record.
    /// </summary>
    public record AdminCreatePlanRequest(
        string Code,
        string Name,
        string? Description,
        decimal MonthlyPrice,
        decimal YearlyPrice,
        Currency Currency,
        int? MaxActiveGroups,
        int? MaxMembersPerGroup,
        bool AllowOnlinePayments,
        bool AllowExternalNotifications,
        bool IsActive,
        int SortOrder);

    /// <summary>
    /// Deliberately excludes Code and IsDefault - Code is the stable
    /// machine key other code references by constant (see
    /// <see cref="Gam3eya.Contracts.Constants.PlanCodes"/>) and must never
    /// change post-creation, and IsDefault has a "exactly one plan has
    /// this" invariant that a simple per-field PATCH can't safely
    /// maintain - reassigning the default plan is a separate, more
    /// deliberate operation this API doesn't expose yet.
    /// </summary>
    public record AdminUpdatePlanRequest(
        string Name,
        string? Description,
        decimal MonthlyPrice,
        decimal YearlyPrice,
        Currency Currency,
        int? MaxActiveGroups,
        int? MaxMembersPerGroup,
        bool AllowOnlinePayments,
        bool AllowExternalNotifications,
        bool IsActive,
        int SortOrder);

    public record AdminSubscriptionListItem(
        Guid Id,
        Guid UserId,
        string UserFullName,
        string UserEmail,
        Guid PlanId,
        string PlanName,
        string PlanCode,
        string Status,
        string BillingCycle,
        DateTime CurrentPeriodStart,
        DateTime CurrentPeriodEnd,
        DateTime? CanceledAt,
        DateTime CreatedAt);

    public record AdminSubscriptionsQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        /// <summary>Matches against the subscriber's first/last name or email.</summary>
        public string? Search { get; init; }

        public Guid? PlanId { get; init; }

        public SubscriptionStatus? Status { get; init; }
    }

    public record AdminPlanSubscriberCount(Guid PlanId, string PlanName, string PlanCode, int Count);

    /// <summary>
    /// Platform-wide subscription health, surfaced above the admin
    /// subscriptions list. <see cref="EstimatedMonthlyRevenue"/> is a
    /// normalized run-rate (yearly plans divided by 12), not actual money
    /// collected to date - that history lives in
    /// SubscriptionPaymentTransaction and isn't aggregated here.
    /// </summary>
    public record AdminSubscriptionStatsResponse(
        int TotalSubscriptions,
        int ActiveSubscriptions,
        int CanceledSubscriptions,
        int ExpiredSubscriptions,
        int PaidActiveSubscriptions,
        IReadOnlyList<AdminPlanSubscriberCount> ActiveByPlan,
        IReadOnlyList<AdminCurrencyAmount> EstimatedMonthlyRevenue);

    /// <summary>
    /// Admin-side grant/upgrade/downgrade/extend of one user's
    /// subscription - bypasses Paymob entirely (e.g. comping a VIP
    /// account, correcting a support issue, or granting a manually-paid
    /// invoice). Always sets Status back to Active, since assigning a
    /// plan implies the admin wants it in effect now.
    /// </summary>
    public record AdminSetUserSubscriptionRequest(
        Guid PlanId,
        BillingCycle BillingCycle,
        DateTime CurrentPeriodEnd);
}
