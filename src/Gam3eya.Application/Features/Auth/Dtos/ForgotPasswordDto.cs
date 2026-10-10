namespace Gam3eya.Application.Features.Auth.Dtos;

public class ForgotPasswordDto
{
    public string Email { get; set; } = null!;
}

/// <summary>Requests a fresh account-confirmation email, e.g. if the original one from registration was lost or its link expired.</summary>
public class ResendEmailConfirmationDto
{
    public string Email { get; set; } = null!;
}
