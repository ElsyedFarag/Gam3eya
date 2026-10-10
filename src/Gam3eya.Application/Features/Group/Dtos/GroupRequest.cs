using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Group.Dtos
{
    public record GroupRequest(
    string Name,
    string? Description,
    decimal ContributionAmount,
    Frequency Frequency,
    DateTime StartDate,
    DateTime? EndDate,
    Currency Currency);
}
