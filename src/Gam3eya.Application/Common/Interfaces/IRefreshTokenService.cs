using Gam3eya.Domain.Entities;

namespace Gam3eya.Application.Common.Interfaces;

/// <summary>
/// Persists and looks up refresh tokens. Kept separate from
/// <see cref="IJwtService"/> because it needs access to the database, while
/// <see cref="IJwtService"/> is a pure, stateless token generator/validator.
/// </summary>
public interface IRefreshTokenService
{
    /// <summary>
    /// Creates and persists a new refresh token. Only the SHA-256 hash is
    /// stored; the returned entity's <see cref="RefreshToken.RawToken"/> is
    /// the one and only time the plaintext value is available - callers must
    /// hand it to the client immediately and not expect to retrieve it again.
    /// </summary>
    Task<RefreshToken> GenerateAsync(
        Guid userId,
        string? createdByIp,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Same as <see cref="GenerateAsync"/> but for rotation: the new token
    /// continues the same device session as <paramref name="previous"/>
    /// (keeps its <see cref="RefreshToken.SessionStartedAt"/>), so the
    /// "active sessions" list shows one stable row per device rather than a
    /// new one every refresh.
    /// </summary>
    Task<RefreshToken> GenerateRotatedAsync(
        RefreshToken previous,
        string? createdByIp,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Every currently-active token for the user, newest activity first.
    /// Because tokens are rotated (the old one is revoked on each refresh),
    /// there is exactly one active token per signed-in device.
    /// </summary>
    Task<IReadOnlyList<RefreshToken>> ListActiveForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Looks up an active token by id, scoped to the owning user so one
    /// user can never address another user's session by guessing an id.
    /// </summary>
    Task<RefreshToken?> GetActiveByIdAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes every active token of the user except the one matching
    /// <paramref name="exceptRawToken"/> (the caller's own device). When
    /// that value is null or unknown, every session is revoked. Returns how
    /// many sessions were revoked.
    /// </summary>
    Task<int> RevokeAllExceptAsync(
        Guid userId,
        string? exceptRawToken,
        string? revokedByIp,
        string reasonRevoked,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// True when the user has signed in before from OTHER device types but
    /// never from <paramref name="deviceLabel"/>. False for a brand-new
    /// account, and also false while there is no labelled history to compare
    /// against (tokens issued before device labels existed) so a rollout
    /// doesn't raise a "new device" alert for every user's next login.
    /// </summary>
    Task<bool> IsNewDeviceAsync(
        Guid userId,
        string deviceLabel,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// One-way hash used to compare a client-supplied raw token with
    /// <see cref="RefreshToken.TokenHash"/> (e.g. to flag "this device").
    /// </summary>
    string ComputeHash(string rawToken);

    /// <summary>
    /// Returns the stored token only if it exists and is currently active
    /// (neither expired nor revoked); otherwise <c>null</c>. Looks the token
    /// up by hashing <paramref name="token"/> and matching against the
    /// stored hash - the raw value is never persisted or compared directly.
    /// </summary>
    Task<RefreshToken?> GetActiveAsync(
        string token,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the stored token regardless of its status (active, expired or
    /// revoked) - <c>null</c> only if no token with this value was ever
    /// issued. Used by <c>RefreshTokenCommandHandler</c> to distinguish "no
    /// such token" from "this exact token was already rotated away", which
    /// is the signal that a refresh token has been reused (e.g. it leaked
    /// and both the legitimate client and an attacker are now racing to use
    /// it) - the rotation family must be revoked entirely in that case, not
    /// just this one request rejected.
    /// </summary>
    Task<RefreshToken?> GetByTokenAsync(
        string token,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes <paramref name="refreshToken"/>. <paramref name="replacedByToken"/>
    /// should be the plaintext new token (or <c>null</c> on plain logout) -
    /// this method hashes it before storing, the same as everywhere else.
    /// </summary>
    Task RevokeAsync(
        RefreshToken refreshToken,
        string? revokedByIp,
        string? reasonRevoked,
        string? replacedByToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes every currently-active refresh token for a user, e.g. after a
    /// password reset, so any previously-issued sessions stop working.
    /// </summary>
    Task RevokeAllActiveForUserAsync(
        Guid userId,
        string? revokedByIp,
        string reasonRevoked,
        CancellationToken cancellationToken = default);
}
