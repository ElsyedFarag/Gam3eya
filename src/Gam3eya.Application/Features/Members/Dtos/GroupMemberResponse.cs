using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Members.Dtos
{
    public record GroupMemberResponse(
        Guid Id,
        Guid GroupId,
        Guid UserId,
        string FirstName,
        string LastName,
        string? Email,
        string? Phone,
        string Role,
        string Status,
        DateTime JoinDate,
        int CollectionOrder,
        decimal ContributionAmount,
        DateTime CreatedAt,
        DateTime? UpdatedAt);


    /// <summary>
    /// CollectionOrder and ContributionAmount are optional: when omitted, the
    /// handler assigns the next free collection order and defaults the
    /// contribution amount to the group's standard contribution.
    /// </summary>
    public record AddGroupMemberRequest(
        Guid UserId,
        GroupMemberRole? Role,
        int? CollectionOrder,
        decimal? ContributionAmount);

    public record UpdateGroupMemberRequest(
    GroupMemberRole Role,
    int CollectionOrder,
    decimal ContributionAmount);

    /// <summary>Single member's outcome from a group draw ("قرعة").</summary>
    public record GroupDrawResultItem(
        Guid MemberId,
        Guid UserId,
        string? FirstName,
        string? LastName,
        int CollectionOrder);

    /// <summary>
    /// Result of RunGroupDrawCommand: every active member's newly-drawn
    /// CollectionOrder, ordered by that order (i.e. Results[0] is whoever
    /// collects first).
    /// </summary>
    public record GroupDrawResponse(
        Guid GroupId,
        DateTime DrawnAt,
        IReadOnlyList<GroupDrawResultItem> Results);

    public record GroupMemberQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        /// <summary>Case-insensitive search over the member's first/last name.</summary>
        public string? Search { get; init; }

        public GroupMemberStatus? Status { get; init; }

        public GroupMemberRole? Role { get; init; }
    }
}