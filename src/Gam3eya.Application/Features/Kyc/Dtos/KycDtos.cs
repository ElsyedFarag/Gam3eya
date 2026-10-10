namespace Gam3eya.Application.Features.Kyc.Dtos
{
    public record MyKycStatusResponse(
        Guid? VerificationId,
        string Status,
        DateTime? SubmittedAt,
        DateTime? ReviewedAt,
        string? RejectionReason);

    public record AdminKycVerificationListItem(
        Guid Id,
        Guid UserId,
        string UserFullName,
        string UserEmail,
        string? FullNameOnId,
        string Status,
        DateTime SubmittedAt);

    public record AdminKycVerificationDetail(
        Guid Id,
        Guid UserId,
        string UserFullName,
        string UserEmail,
        string? UserPhoneNumber,
        string? FullNameOnId,
        string Status,
        DateTime SubmittedAt,
        DateTime? ReviewedAt,
        string? ReviewedByName,
        string? RejectionReason);
}
