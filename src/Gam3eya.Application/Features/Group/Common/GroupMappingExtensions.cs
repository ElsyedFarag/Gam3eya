using Gam3eya.Application.Features.Group.Dtos;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Group.Common
{
    public static class GroupMappingExtensions
    {
        public static GroupResponse ToResponse(this Domain.Entities.Group group)
        {
            var activeMembersCount = group.Members?
                .Count(m => m.Status == GroupMemberStatus.Active)
                ?? 0;

            return new GroupResponse(
                group.Id,
                group.Name,
                group.Description,
                group.ContributionAmount,
                group.Frequency.ToString(),
                group.StartDate,
                group.EndDate,
                group.Currency.ToString(),
                group.Status.ToString(),
                activeMembersCount,
                group.CreatedAt,
                group.CreatedBy,
                group.UpdatedAt);
        }
    }
}
