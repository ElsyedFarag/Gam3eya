using System.Security.Claims;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Application.Features.Auth.Commands;

public record RefreshTokenCommand(
    string AccessToken,
    string RefreshToken,
    string? IpAddress = null
) : IRequest<RefreshTokenResult>;

public record RefreshTokenResult(
    string AccessToken,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt
);

public class RefreshTokenCommandHandler
    : IRequestHandler<RefreshTokenCommand, RefreshTokenResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtService _jwtService;
    private readonly IRefreshTokenService _refreshTokenService;
    private readonly ILogger<RefreshTokenCommandHandler> _logger;

    public RefreshTokenCommandHandler(
        UserManager<ApplicationUser> userManager,
        IJwtService jwtService,
        IRefreshTokenService refreshTokenService,
        ILogger<RefreshTokenCommandHandler> logger)
    {
        _userManager = userManager;
        _jwtService = jwtService;
        _refreshTokenService = refreshTokenService;
        _logger = logger;
    }

    public async Task<RefreshTokenResult> Handle(
        RefreshTokenCommand request,
        CancellationToken cancellationToken)
    {
        var principal = _jwtService.GetPrincipalFromExpiredToken(request.AccessToken);

        var userIdClaim = principal?.FindFirstValue(ClaimTypes.NameIdentifier);

        if (principal is null ||
            string.IsNullOrWhiteSpace(userIdClaim) ||
            !Guid.TryParse(userIdClaim, out var userId))
        {
            throw new UnauthorizedAccessException("Invalid access token.");
        }

        var storedToken = await _refreshTokenService.GetActiveAsync(
            request.RefreshToken,
            cancellationToken);

        if (storedToken is null || storedToken.UserId != userId)
        {
            // Distinguish "never issued"/"wrong user" from "this exact
            // token used to be valid but was already rotated away or
            // revoked" - the latter is reuse-detection territory: a
            // refresh token is single-use by design (see RefreshToken's
            // doc comment), so someone presenting one that was already
            // consumed almost certainly means the token leaked and both
            // the legitimate holder and an attacker are now racing to use
            // it. Revoke the whole session family rather than just
            // rejecting this one request, so the leaked token (and its
            // already-issued successors) stop working immediately.
            var anyStatusToken = await _refreshTokenService.GetByTokenAsync(
                request.RefreshToken,
                cancellationToken);

            if (anyStatusToken is { UserId: var reuseUserId }
                && reuseUserId == userId
                && anyStatusToken.IsRevoked)
            {
                _logger.LogWarning(
                    "[Auth] Refresh token reuse detected for UserId={UserId} - a previously " +
                    "rotated-away refresh token was presented again. Revoking every active " +
                    "refresh token for this user as a precaution. IpAddress={IpAddress}",
                    userId, request.IpAddress);

                await _refreshTokenService.RevokeAllActiveForUserAsync(
                    userId,
                    request.IpAddress,
                    reasonRevoked: "Refresh token reuse detected - possible token theft.",
                    cancellationToken);
            }

            throw new UnauthorizedAccessException(
                "Invalid or expired refresh token.");
        }

        var user = await _userManager.FindByIdAsync(userId.ToString());

        if (user is null || !user.IsActive)
        {
            throw new UnauthorizedAccessException("Invalid access token.");
        }

        var newRefreshToken = await _refreshTokenService.GenerateRotatedAsync(
            storedToken,
            request.IpAddress,
            cancellationToken);

        await _refreshTokenService.RevokeAsync(
            storedToken,
            request.IpAddress,
            reasonRevoked: "Replaced by new token",
            replacedByToken: newRefreshToken.RawToken,
            cancellationToken);

        var roles = await _userManager.GetRolesAsync(user);
        var newAccessToken = _jwtService.GenerateAccessToken(user, roles);

        return new RefreshTokenResult(
            newAccessToken,
            newRefreshToken.RawToken!,
            newRefreshToken.ExpiresAt);
    }
}
