namespace Gam3eya.Application.Features.Users.Dtos
{
    /// <summary>
    /// The authenticated user's own profile. Unlike <see cref="UserLookupResponse"/>
    /// (which is what someone else sees about this user), this is returned
    /// only to the user themselves, so it's safe to include unmasked contact
    /// details and account-level flags.
    /// </summary>
    public record UserProfileResponse(
        Guid Id,
        string FirstName,
        string LastName,
        string Email,
        bool EmailConfirmed,
        string? PhoneNumber,
        bool PhoneNumberConfirmed,
        bool TwoFactorEnabled,
        bool ExternalNotificationsEnabled,
        bool SmsFallbackEnabled,
        DateTime CreatedAt,
        string? ProfilePictureUrl);
}
