using System.Security.Cryptography;
using System.Text;
using Gam3eya.Application.Common.Helpers;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Options;
using Gam3eya.Domain.Entities;
using Gam3eya.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Gam3eya.Infrastructure.Identity;

public class RefreshTokenService : IRefreshTokenService
{
    private readonly Gam3eyaDbContext _dbContext;
    private readonly IJwtService _jwtService;
    private readonly JwtSettings _jwtSettings;
    private readonly ICurrentUserService _currentUser;

    public RefreshTokenService(
        Gam3eyaDbContext dbContext,
        IJwtService jwtService,
        IOptions<JwtSettings> jwtOptions,
        ICurrentUserService currentUser)
    {
        _dbContext = dbContext;
        _jwtService = jwtService;
        _jwtSettings = jwtOptions.Value;
        _currentUser = currentUser;
    }

    public async Task<RefreshToken> GenerateAsync(
        Guid userId,
        string? createdByIp,
        CancellationToken cancellationToken = default)
    {
        var rawToken = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = Hash(rawToken),
            RawToken = rawToken,
            ExpiresAt = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpiryDays),
            CreatedAt = DateTime.UtcNow,
            CreatedByIp = createdByIp,
            UserAgent = UserAgentDescriber.Truncate(_currentUser.UserAgent),
            DeviceLabel = UserAgentDescriber.Describe(_currentUser.UserAgent),
            SessionStartedAt = DateTime.UtcNow
        };

        _dbContext.RefreshTokens.Add(refreshToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return refreshToken;
    }

    public async Task<RefreshToken> GenerateRotatedAsync(
        RefreshToken previous,
        string? createdByIp,
        CancellationToken cancellationToken = default)
    {
        var rawToken = _jwtService.GenerateRefreshToken();

        // Prefer the UA of the refresh request itself (it is what the
        // device is using right now); fall back to the previous token's
        // label if the header is missing.
        var currentUa = UserAgentDescriber.Truncate(_currentUser.UserAgent);

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = previous.UserId,
            TokenHash = Hash(rawToken),
            RawToken = rawToken,
            ExpiresAt = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpiryDays),
            CreatedAt = DateTime.UtcNow,
            CreatedByIp = createdByIp,
            UserAgent = currentUa ?? previous.UserAgent,
            DeviceLabel = currentUa is null
                ? previous.DeviceLabel
                : UserAgentDescriber.Describe(currentUa),
            SessionStartedAt = previous.SessionStartedAt ?? previous.CreatedAt
        };

        _dbContext.RefreshTokens.Add(refreshToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return refreshToken;
    }

    public async Task<IReadOnlyList<RefreshToken>> ListActiveForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        return await _dbContext.RefreshTokens
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.RevokedAt == null && x.ExpiresAt > now)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<RefreshToken?> GetActiveByIdAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        return await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(
                x => x.Id == sessionId
                     && x.UserId == userId
                     && x.RevokedAt == null
                     && x.ExpiresAt > now,
                cancellationToken);
    }

    public async Task<int> RevokeAllExceptAsync(
        Guid userId,
        string? exceptRawToken,
        string? revokedByIp,
        string reasonRevoked,
        CancellationToken cancellationToken = default)
    {
        var exceptHash = string.IsNullOrWhiteSpace(exceptRawToken) ? null : Hash(exceptRawToken);
        var now = DateTime.UtcNow;

        var tokens = await _dbContext.RefreshTokens
            .Where(x => x.UserId == userId
                        && x.RevokedAt == null
                        && x.ExpiresAt > now
                        && (exceptHash == null || x.TokenHash != exceptHash))
            .ToListAsync(cancellationToken);

        foreach (var token in tokens)
        {
            token.RevokedAt = now;
            token.RevokedByIp = revokedByIp;
            token.ReasonRevoked = reasonRevoked;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return tokens.Count;
    }

    public async Task<bool> IsNewDeviceAsync(
        Guid userId,
        string deviceLabel,
        CancellationToken cancellationToken = default)
    {
        var labelled = _dbContext.RefreshTokens
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.DeviceLabel != null);

        if (!await labelled.AnyAsync(cancellationToken))
        {
            return false;
        }

        return !await labelled.AnyAsync(x => x.DeviceLabel == deviceLabel, cancellationToken);
    }

    public string ComputeHash(string rawToken) => Hash(rawToken);

    public async Task<RefreshToken?> GetActiveAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = Hash(token);

        var refreshToken = await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);

        return refreshToken is { IsActive: true } ? refreshToken : null;
    }

    public async Task<RefreshToken?> GetByTokenAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = Hash(token);

        return await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);
    }

    public async Task RevokeAsync(
        RefreshToken refreshToken,
        string? revokedByIp,
        string? reasonRevoked,
        string? replacedByToken,
        CancellationToken cancellationToken = default)
    {
        refreshToken.RevokedAt = DateTime.UtcNow;
        refreshToken.RevokedByIp = revokedByIp;
        refreshToken.ReasonRevoked = reasonRevoked;
        refreshToken.ReplacedByTokenHash = replacedByToken is null ? null : Hash(replacedByToken);

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// SHA-256 is sufficient (not bcrypt/PBKDF2-class) here because, unlike a
    /// password, a refresh token is already a long, high-entropy random
    /// value - the hash only needs to prevent a database read alone from
    /// yielding a usable token, not resist offline guessing of a
    /// low-entropy secret.
    /// </summary>
    private static string Hash(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes);
    }

    public async Task RevokeAllActiveForUserAsync(
        Guid userId,
        string? revokedByIp,
        string reasonRevoked,
        CancellationToken cancellationToken = default)
    {
        var tokens = await _dbContext.RefreshTokens
            .Where(x => x.UserId == userId && x.RevokedAt == null)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;

        foreach (var token in tokens.Where(t => t.IsActive))
        {
            token.RevokedAt = now;
            token.RevokedByIp = revokedByIp;
            token.ReasonRevoked = reasonRevoked;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
