using Gam3eya.Application.Features.Cycles.Dtos;

namespace Gam3eya.Application.Features.Cycles.Common
{
    public static class CycleMappingExtensions
    {
        public static GroupCycleResponse ToResponse(this Domain.Entities.GroupCycle cycle)
        {
            return new GroupCycleResponse(
                cycle.Id,
                cycle.GroupId,
                cycle.CycleNumber,
                cycle.StartDate,
                cycle.DueDate,
                cycle.BeneficiaryMemberId,
                cycle.BeneficiaryMember?.User?.FirstName,
                cycle.BeneficiaryMember?.User?.LastName,
                cycle.ExpectedPayoutAmount,
                cycle.Status.ToString(),
                cycle.CreatedAt,
                cycle.UpdatedAt);
        }
    }
}
