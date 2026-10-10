using Gam3eya.Application.Features.Members.Dtos;

namespace Gam3eya.Application.Features.Members.Common
{
    public static class MemberMappingExtensions
    {
        public static GroupMemberResponse ToResponse(this Domain.Entities.GroupMember member)
        {
            return new GroupMemberResponse(
                member.Id,
                member.GroupId,
                member.UserId,
                member.User?.FirstName ?? string.Empty,
                member.User?.LastName ?? string.Empty,
                member.User?.Email,
                member.User?.PhoneNumber,
                member.Role.ToString(),
                member.Status.ToString(),
                member.JoinDate,
                member.CollectionOrder,
                member.ContributionAmount,
                member.CreatedAt,
                member.UpdatedAt);
        }
    }
}