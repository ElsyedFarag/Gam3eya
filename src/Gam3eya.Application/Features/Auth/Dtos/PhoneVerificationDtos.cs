namespace Gam3eya.Application.Features.Auth.Dtos;

/// <summary>PhoneNumber is optional - omit it to (re)verify the number already on the account.</summary>
public class RequestPhoneVerificationDto
{
    public string? PhoneNumber { get; set; }
}

public class VerifyPhoneNumberDto
{
    public string PhoneNumber { get; set; } = null!;
    public string Code { get; set; } = null!;
}
