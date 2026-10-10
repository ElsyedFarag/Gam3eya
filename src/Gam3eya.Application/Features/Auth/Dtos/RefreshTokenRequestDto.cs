namespace Gam3eya.Application.Features.Auth.Dtos;

public class RefreshTokenRequestDto
{
    /// <summary>The (possibly already expired) access token issued at login.</summary>
    public string AccessToken { get; set; } = null!;

    public string RefreshToken { get; set; } = null!;
}
