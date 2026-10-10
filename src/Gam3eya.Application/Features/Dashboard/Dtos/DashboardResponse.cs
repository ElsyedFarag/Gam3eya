namespace Gam3eya.Application.Features.Dashboard.Dtos
{
    /// <summary>
    /// A Group's Currency is chosen independently per Group (see
    /// CreateGroupCommand) - a caller who belongs to groups in more than
    /// one currency has money that simply cannot be added into a single
    /// number without being misleading. This breaks the monetary totals
    /// out per currency instead of collapsing them into one figure that
    /// would silently imply they're all the same currency (see also
    /// formatCurrency's default of "EGP" on the frontend, which used to
    /// get slapped onto that single mixed-currency figure).
    /// </summary>
    public record CurrencyDashboardTotals(
        string Currency,
        decimal TotalCollected,
        decimal TotalOutstanding,
        decimal TotalPayouts);

    public record DashboardResponse(
        int GroupsCount,
        int ActiveGroupsCount,
        int MembersCount,
        IReadOnlyList<CurrencyDashboardTotals> Totals,
        int OverdueInstallments,
        int UpcomingInstallments);
}
