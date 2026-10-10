using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Cycles.Dtos
{
    public record GroupCycleResponse(
        Guid Id,
        Guid GroupId,
        int CycleNumber,
        DateTime StartDate,
        DateTime DueDate,
        Guid BeneficiaryMemberId,
        string? BeneficiaryFirstName,
        string? BeneficiaryLastName,
        decimal ExpectedPayoutAmount,
        string Status,
        DateTime CreatedAt,
        DateTime? UpdatedAt);

    public record GroupCycleQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        public GroupCycleStatus? Status { get; init; }
    }
}
