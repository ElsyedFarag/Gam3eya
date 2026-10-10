using Gam3eya.Application.Features.Guarantors.Dtos;

namespace Gam3eya.Application.Features.Guarantors.Common
{
    public static class GuarantorMappingExtensions
    {
        public static GuarantorResponse ToResponse(this Domain.Entities.Guarantor guarantor)
            => new(
                guarantor.Id,
                guarantor.GroupId,
                guarantor.Group.Name,
                guarantor.GroupMemberId,
                $"{guarantor.GroupMember.User.FirstName} {guarantor.GroupMember.User.LastName}",
                guarantor.GuarantorUserId,
                $"{guarantor.GuarantorUser.FirstName} {guarantor.GuarantorUser.LastName}",
                guarantor.GuarantorUser.Email ?? string.Empty,
                guarantor.RequestedByUserId,
                $"{guarantor.RequestedByUser.FirstName} {guarantor.RequestedByUser.LastName}",
                guarantor.Status.ToString(),
                guarantor.CreatedAt,
                guarantor.RespondedAt,
                guarantor.RejectionReason,
                guarantor.RevokedAt,
                guarantor.RevocationReason);
    }
}
