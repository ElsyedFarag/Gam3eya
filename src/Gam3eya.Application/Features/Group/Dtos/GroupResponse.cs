using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Group.Dtos
{
    public record GroupResponse(
        Guid Id,
        string Name,
        string? Description,
        decimal ContributionAmount,
        string Frequency,
        DateTime StartDate,
        DateTime? EndDate,
        string Currency,
        string Status,
        int MembersCount,
        DateTime CreatedAt,
        string? CreatedBy,
        DateTime? UpdatedAt,
        // Null when the caller has no in-group role, e.g. a global admin
        // viewing a group they aren't a member of. Lets the frontend gate
        // management UI (edit/lifecycle actions, member management, trust
        // scores) without guessing or firing doomed requests.
        string? CurrentUserRole = null);
}
