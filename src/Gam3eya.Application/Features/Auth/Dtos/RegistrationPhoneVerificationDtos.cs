namespace Gam3eya.Application.Features.Auth.Dtos;

/// <summary>
/// Verifies the OTP sent at registration, from the registration page's
/// inline second step - unauthenticated, identified by <see cref="UserId"/>
/// (from RegisterDto's response) rather than a bearer token, since
/// registering no longer issues one. See VerifyRegistrationPhoneCommand.
/// </summary>
public class VerifyRegistrationPhoneDto
{
    public Guid UserId { get; set; }
    public string PhoneNumber { get; set; } = null!;
    public string Code { get; set; } = null!;
}

/// <summary>Re-sends the OTP for the same inline step, if the original send failed or expired.</summary>
public class ResendRegistrationPhoneOtpDto
{
    public Guid UserId { get; set; }
}
