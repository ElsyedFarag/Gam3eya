namespace Gam3eya.Application.Features.Users.Dtos
{
    /// <summary>
    /// Deliberately minimal - this is returned to someone who is *not*
    /// necessarily already connected to this user (e.g. a group Owner
    /// looking the invitee up by email/phone before inviting them), so it
    /// exposes just enough to confirm "yes, that's the right person"
    /// without leaking their full contact details.
    /// </summary>
    public record UserLookupResponse(
        Guid Id,
        string FirstName,
        string LastName,
        string? MaskedEmail,
        string? MaskedPhoneNumber);
}
