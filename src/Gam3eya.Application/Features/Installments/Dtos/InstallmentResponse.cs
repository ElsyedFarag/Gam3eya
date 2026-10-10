using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Installments.Dtos
{
    public record InstallmentResponse(
        Guid Id,
        Guid GroupId,
        Guid GroupCycleId,
        int CycleNumber,
        Guid GroupMemberId,
        string? MemberFirstName,
        string? MemberLastName,
        decimal Amount,
        decimal PaidAmount,
        decimal RemainingAmount,
        string Status,
        DateTime DueDate,
        DateTime? PaidAt,
        DateTime CreatedAt,
        DateTime? UpdatedAt);

    /// <summary>Query parameters for GET /api/groups/{groupId}/installments.</summary>
    public record GroupInstallmentQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        public InstallmentStatus? Status { get; init; }
    }

    /// <summary>Query parameters for GET /api/members/{memberId}/installments.</summary>
    public record MemberInstallmentQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        public InstallmentStatus? Status { get; init; }
    }

    /// <summary>
    /// Query parameters for GET /api/installments/overdue. GroupId is only
    /// honored for global admins narrowing the system-wide view; other
    /// callers are always scoped to their own installments.
    /// </summary>
    public record OverdueInstallmentQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        public Guid? GroupId { get; init; }
    }

    /// <summary>
    /// Query parameters for GET /api/installments/upcoming. DaysAhead bounds
    /// how far into the future "upcoming" looks (default 30, capped by the
    /// handler).
    /// </summary>
    public record UpcomingInstallmentQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        public Guid? GroupId { get; init; }

        public int DaysAhead { get; init; } = 30;
    }
}
