using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Invitations.Dtos
{
    public record InvitationResponse(
        Guid Id,
        Guid GroupId,
        string GroupName,
        Guid InvitedUserId,
        string InvitedUserFirstName,
        string InvitedUserLastName,
        string Token,
        string Status,
        DateTime ExpiresAt,
        DateTime CreatedAt);

    public record CreateInvitationRequest(
        Guid InvitedUserId);

    public record InvitationQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        /// <summary>Filters the caller's invitations by status (e.g. Pending only).</summary>
        public InvitationStatus? Status { get; init; }
    }
}