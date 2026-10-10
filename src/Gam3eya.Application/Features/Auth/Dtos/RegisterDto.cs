namespace Gam3eya.Application.Features.Auth.Dtos;

public class RegisterDto
{
    public string FirstName { get; set; } = null!;
    public string LastName { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string PhoneNumber { get; set; } = null!;
    public string Password { get; set; } = null!;

    /// <summary>
    /// Must be true - checked by RegisterCommandValidator, not just
    /// assumed truthy because the field was present. The frontend's
    /// register form gates its submit button on the same checkbox, but
    /// the server-side check is what actually matters (see
    /// RegisterCommandValidator).
    /// </summary>
    public bool AcceptTerms { get; set; }
}
