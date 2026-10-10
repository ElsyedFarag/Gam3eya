namespace Gam3eya.Application.Features.Admin.Dtos
{
    public record AdminCurrencyTotals(string Currency, decimal TotalCollected, decimal TotalOutstanding, decimal TotalPayouts);

    /// <summary>
    /// Platform-wide, not scoped to any single group - only meaningful to
    /// SuperAdmin/Admin, unlike Features.Dashboard.GetDashboardQuery which
    /// is "my groups only" for a regular member.
    /// </summary>
    public record AdminDashboardResponse(
        int TotalUsers,
        int ActiveUsers,
        int InactiveUsers,
        int NewUsersLast7Days,
        int TotalGroups,
        int ActiveGroups,
        int PausedGroups,
        int CompletedGroups,
        int CancelledGroups,
        int TotalMembers,
        IReadOnlyList<AdminCurrencyTotals> Totals);

    public record AdminUserListItem(
        Guid Id,
        string FullName,
        string Email,
        string? PhoneNumber,
        bool EmailConfirmed,
        bool PhoneNumberConfirmed,
        bool IsActive,
        IReadOnlyList<string> Roles,
        int GroupsCount,
        DateTime CreatedAt,
        DateTime? LastLoginAt);

    public record AdminUserGroupMembership(Guid GroupId, string GroupName, string Role, string Status);

    public record AdminUserDetailResponse(
        Guid Id,
        string FullName,
        string Email,
        string? PhoneNumber,
        bool EmailConfirmed,
        bool PhoneNumberConfirmed,
        bool TwoFactorEnabled,
        bool IsActive,
        IReadOnlyList<string> Roles,
        DateTime CreatedAt,
        DateTime? LastLoginAt,
        IReadOnlyList<AdminUserGroupMembership> Groups);

    public record AdminGroupListItem(
        Guid Id,
        string Name,
        string Status,
        string Currency,
        decimal ContributionAmount,
        string Frequency,
        int MembersCount,
        string? OwnerName,
        DateTime StartDate,
        DateTime CreatedAt);

    public record AdminUsersQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        public string? Search { get; init; }

        public bool? IsActive { get; init; }
    }

    public record AdminGroupsQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        public string? Search { get; init; }

        public Domain.Enums.Status? Status { get; init; }
    }
}
