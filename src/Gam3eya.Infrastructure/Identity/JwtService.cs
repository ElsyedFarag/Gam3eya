using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Options;
using Gam3eya.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Gam3eya.Infrastructure.Identity;

public class JwtService : IJwtService
{
    private readonly JwtSettings _jwtSettings;

    public JwtService(IOptions<JwtSettings> jwtOptions)
    {
        _jwtSettings = jwtOptions.Value;
    }

    public string GenerateAccessToken(
        ApplicationUser user,
        IList<string> roles)
    {
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_jwtSettings.SecretKey));

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),

            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(ClaimTypes.Name, user.UserName ?? string.Empty)
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(
                _jwtSettings.ExpiryMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        var randomBytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);

        return Convert.ToBase64String(randomBytes);
    }

    public ClaimsPrincipal? GetPrincipalFromExpiredToken(string accessToken)
    {
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_jwtSettings.SecretKey));

        var tokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = _jwtSettings.Issuer,
            ValidAudience = _jwtSettings.Audience,
            IssuerSigningKey = key,
            // The whole point of this method is to accept an access token
            // that has already expired, so lifetime validation is skipped
            // here; the caller still needs a valid *refresh* token before any
            // new access token is issued.
            ValidateLifetime = false,
            ClockSkew = TimeSpan.Zero
        };

        var tokenHandler = new JwtSecurityTokenHandler();

        ClaimsPrincipal principal;
        SecurityToken securityToken;

        try
        {
            principal = tokenHandler.ValidateToken(
                accessToken,
                tokenValidationParameters,
                out securityToken);
        }
        catch
        {
            return null;
        }

        var isValidJwt = securityToken is JwtSecurityToken jwtSecurityToken
            && jwtSecurityToken.Header.Alg.Equals(
                SecurityAlgorithms.HmacSha256,
                StringComparison.InvariantCultureIgnoreCase);

        return isValidJwt ? principal : null;
    }

    /// <summary>
    /// Claim value distinguishing a 2FA challenge token from a real access
    /// token; see <see cref="TwoFactorPurposeClaimType"/>. Public because
    /// <c>DependencyInjection.AddJwtAuthentication</c>'s
    /// <c>JwtBearerEvents.OnTokenValidated</c> must reject any token
    /// carrying this claim before the normal authentication/authorization
    /// pipeline treats it as a real, fully-privileged access token - a
    /// challenge token is signed with the same key/issuer/audience as a
    /// real one and carries no role claims, so without that explicit check
    /// it would otherwise pass every <c>[Authorize]</c> endpoint that has
    /// no specific role requirement, letting a leaked or intercepted
    /// challenge token skip two-factor verification entirely instead of
    /// being usable only against <c>/auth/2fa/verify</c> and
    /// <c>/auth/2fa/resend</c> (which read it from the request body, not
    /// from the Authorization header, and never go through this scheme).
    /// </summary>
    public const string TwoFactorPurpose = "2fa_challenge";

    /// <summary>Custom (non-registered) claim type used only by the two-factor challenge token, never present on a normal access token.</summary>
    public const string TwoFactorPurposeClaimType = "purpose";

    public string GenerateTwoFactorChallengeToken(Guid userId)
    {
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_jwtSettings.SecretKey));

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(TwoFactorPurposeClaimType, TwoFactorPurpose)
        };

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(
                _jwtSettings.TwoFactorChallengeExpiryMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }

    public Guid? ValidateTwoFactorChallengeToken(string challengeToken)
    {
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_jwtSettings.SecretKey));

        var tokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = _jwtSettings.Issuer,
            ValidAudience = _jwtSettings.Audience,
            IssuerSigningKey = key,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };

        var tokenHandler = new JwtSecurityTokenHandler();

        ClaimsPrincipal principal;
        SecurityToken securityToken;

        try
        {
            principal = tokenHandler.ValidateToken(
                challengeToken,
                tokenValidationParameters,
                out securityToken);
        }
        catch
        {
            return null;
        }

        var isValidJwt = securityToken is JwtSecurityToken jwtSecurityToken
            && jwtSecurityToken.Header.Alg.Equals(
                SecurityAlgorithms.HmacSha256,
                StringComparison.InvariantCultureIgnoreCase);

        var purpose = principal.FindFirstValue(TwoFactorPurposeClaimType);
        if (!isValidJwt || purpose != TwoFactorPurpose)
        {
            return null;
        }

        // JwtSecurityTokenHandler maps the inbound "sub" claim to
        // ClaimTypes.NameIdentifier by default (MapInboundClaims = true), so
        // looking up only "sub" returns null and every valid challenge token
        // was rejected as "expired". Accept either form.
        var subject = principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(subject, out var userId) ? userId : null;
    }
}
