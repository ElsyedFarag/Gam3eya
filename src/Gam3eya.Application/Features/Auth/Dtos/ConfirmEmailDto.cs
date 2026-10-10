namespace Gam3eya.Application.Features.Auth.Dtos;

public class ConfirmEmailDto
{
    public string UserId { get; set; } = null!;
    public string Token { get; set; } = null!;
}
