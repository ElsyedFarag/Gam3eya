namespace Gam3eya.Application.Features.Users.Dtos
{
    /// <summary>Request body for <c>PUT /api/users/me</c> - editable profile fields only (see <see cref="Gam3eya.Application.Features.Users.Commands.UpdateMyProfile.UpdateMyProfileCommand"/> for what's deliberately excluded).</summary>
    public class UpdateMyProfileDto
    {
        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        public bool ExternalNotificationsEnabled { get; set; }
        public bool SmsFallbackEnabled { get; set; }
    }
}
