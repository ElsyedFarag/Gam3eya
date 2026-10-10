
using System.Security.Claims;
using Gam3eya.Domain.Entities;

namespace Gam3eya.Application.Common.Interfaces;

public interface IJwtService
{
    string GenerateAccessToken(ApplicationUser user, IList<string> roles);

    /// <summary>
    /// Generates a cryptographically random opaque refresh token. This is not
    /// a JWT itself; it is only ever looked up against the RefreshTokens
    /// table, so it carries no claims of its own.
    /// </summary>
    string GenerateRefreshToken();

    /// <summary>
    /// Extracts the claims principal from an access token while ignoring its
    /// expiration, so an already-expired access token can still be matched to
    /// a user during the refresh-token flow. Returns <c>null</c> if the token
    /// is malformed or its signature does not validate.
    /// </summary>
    ClaimsPrincipal? GetPrincipalFromExpiredToken(string accessToken);

    /// <summary>
    /// Issues a short-lived, single-purpose JWT identifying <paramref name="userId"/>
    /// as having already passed the password check for a two-factor login,
    /// but not yet the OTP step. Carries a distinct <c>purpose</c> claim so it
    /// can never be accepted by <see cref="GetPrincipalFromExpiredToken"/> or
    /// used as a real access token, even though it's signed with the same key.
    /// </summary>
    string GenerateTwoFactorChallengeToken(Guid userId);

    /// <summary>
    /// Validates a token issued by <see cref="GenerateTwoFactorChallengeToken"/>
    /// (signature, expiry, and the <c>purpose</c> claim) and returns the user
    /// id it was issued for, or <c>null</c> if the token is missing, expired,
    /// malformed, or not actually a two-factor challenge token.
    /// </summary>
    Guid? ValidateTwoFactorChallengeToken(string challengeToken);
}
