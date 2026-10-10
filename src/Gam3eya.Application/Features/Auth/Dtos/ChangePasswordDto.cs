namespace Gam3eya.Application.Features.Auth.Dtos;

/// <summary>Changes the password for the calling (already authenticated) user. Requires the current password.</summary>
public class ChangePasswordDto
{
    public string CurrentPassword { get; set; } = null!;
    public string NewPassword { get; set; } = null!;
    public string ConfirmPassword { get; set; } = null!;
}
