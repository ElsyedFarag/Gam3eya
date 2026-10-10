namespace Gam3eya.Application.Features.Guarantors.Dtos
{
    public record GuarantorResponse(
        Guid Id,
        Guid GroupId,
        string GroupName,
        Guid GroupMemberId,
        string MemberName,
        Guid GuarantorUserId,
        string GuarantorName,
        string GuarantorEmail,
        Guid RequestedByUserId,
        string RequestedByName,
        string Status,
        DateTime CreatedAt,
        DateTime? RespondedAt,
        string? RejectionReason,
        DateTime? RevokedAt,
        string? RevocationReason);
}
