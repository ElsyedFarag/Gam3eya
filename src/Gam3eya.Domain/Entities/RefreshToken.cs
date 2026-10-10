using System.ComponentModel.DataAnnotations.Schema;
using Gam3eya.Domain.Common;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// A long-lived opaque token used to obtain new access tokens without asking
/// the user to log in again. Tokens are rotated on every refresh: the token
/// used is revoked and replaced by a brand-new one (see
/// <see cref="ReplacedByTokenHash"/>), which limits the damage a stolen token
/// can do to a single use.
/// </summary>
public class RefreshToken : BaseEntity
{
    public Guid UserId { get; set; }

    /// <summary>
    /// SHA-256 hash of the opaque token value. The raw token is only ever
    /// held in memory (see <see cref="RawToken"/>) long enough to hand back
    /// to the client once at issuance/rotation time - it is never persisted,
    /// so a database leak alone can't be used to impersonate a session.
    /// </summary>
    public string TokenHash { get; set; } = string.Empty;

    /// <summary>
    /// Transient, unmapped holder for the plaintext token. Only populated by
    /// <c>IRefreshTokenService.GenerateAsync</c> on the freshly-created
    /// instance so the caller can return it to the client; never read back
    /// from the database.
    /// </summary>
    [NotMapped]
    public string? RawToken { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string? CreatedByIp { get; set; }

    /// <summary>
    /// Raw User-Agent of the device that obtained this token (truncated to
    /// the column length). Shown to the user in the "active sessions" list
    /// so they can recognise - or not recognise - a device.
    /// </summary>
    public string? UserAgent { get; set; }

    /// <summary>
    /// Human-readable device summary derived from <see cref="UserAgent"/>
    /// (e.g. "Chrome على Windows"). Stored rather than recomputed so the
    /// label stays stable if the parsing rules change later.
    /// </summary>
    public string? DeviceLabel { get; set; }

    /// <summary>
    /// When the login that started this rotation chain happened. Copied
    /// forward on every rotation so the UI can show "signed in since"
    /// instead of the (always recent) creation time of the latest token.
    /// Null only for tokens issued before this column existed.
    /// </summary>
    public DateTime? SessionStartedAt { get; set; }

    public DateTime? RevokedAt { get; set; }

    public string? RevokedByIp { get; set; }

    /// <summary>
    /// Hash of the token that replaced this one during rotation (same
    /// hashing as <see cref="TokenHash"/>), kept for audit/chain-of-custody
    /// purposes without ever storing a usable raw token at rest.
    /// </summary>
    public string? ReplacedByTokenHash { get; set; }

    public string? ReasonRevoked { get; set; }

    public ApplicationUser User { get; set; } = null!;

    public bool IsExpired => DateTime.UtcNow >= ExpiresAt;

    public bool IsRevoked => RevokedAt is not null;

    public bool IsActive => !IsRevoked && !IsExpired;
}
