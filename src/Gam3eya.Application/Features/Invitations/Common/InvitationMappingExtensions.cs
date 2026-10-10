using Gam3eya.Application.Features.Invitations.Dtos;

namespace Gam3eya.Application.Features.Invitations.Common
{
    public static class InvitationMappingExtensions
    {
        public static InvitationResponse ToResponse(this Domain.Entities.Invitation invitation)
        {
            return new InvitationResponse(
                invitation.Id,
                invitation.GroupId,
                invitation.Group?.Name ?? string.Empty,
                invitation.InvitedUserId,
                invitation.InvitedUser?.FirstName ?? string.Empty,
                invitation.InvitedUser?.LastName ?? string.Empty,
                invitation.Token,
                invitation.Status.ToString(),
                invitation.ExpiresAt,
                invitation.CreatedAt);
        }
    }
}