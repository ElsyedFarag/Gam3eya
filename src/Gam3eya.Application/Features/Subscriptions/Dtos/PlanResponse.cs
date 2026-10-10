namespace Gam3eya.Application.Features.Subscriptions.Dtos
{
    public record PlanResponse(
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
        bool IsDefault);
}
