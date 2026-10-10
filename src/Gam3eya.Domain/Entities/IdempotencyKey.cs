using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// Backs the <c>Idempotency-Key</c> header on state-changing endpoints
/// (see <c>Gam3eya.API.Common.IdempotentAttribute</c>). One row is reserved
/// per (User, HttpMethod, RequestPath, Key) *before* the underlying command
/// runs; once the response is known it is cached here so a client retry -
/// same key, same endpoint, same body - gets back the exact original
/// response instead of re-running the command and, e.g., recording the
/// same Payment twice. A unique index on that same tuple is what actually
/// makes this race-safe when two identical requests land at the same
/// instant, not just this row's Status field.
/// </summary>
public class IdempotencyKey : BaseEntity
{
    /// <summary>The client-supplied value of the Idempotency-Key header.</summary>
    public string Key { get; set; } = null!;

    /// <summary>Scopes the key to one action - the same key value reused on a different endpoint is a different reservation, never a replay of this one.</summary>
    public string RequestPath { get; set; } = null!;

    public string HttpMethod { get; set; } = null!;

    /// <summary>Scopes the key to the caller who created it, so one user can never retrieve another user's cached response by guessing/reusing a key.</summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// SHA-256 hash (hex) of the request payload. Lets a retry with the
    /// exact same body be told apart from an accidental key reuse with a
    /// *different* body - the latter is a client bug, not a legitimate
    /// retry, and must never replay the wrong cached response.
    /// </summary>
    public string RequestBodyHash { get; set; } = null!;

    public IdempotencyKeyStatus Status { get; set; } = IdempotencyKeyStatus.InProgress;

    /// <summary>Set once Status is Completed - the exact HTTP status/body/content-type replayed to a later retry.</summary>
    public int? ResponseStatusCode { get; set; }
    public string? ResponseBody { get; set; }
    public string? ResponseContentType { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>After this point the key is treated as if it never existed - the same value can legitimately be reused for a brand-new request.</summary>
    public DateTime ExpiresAt { get; set; }

    public ApplicationUser User { get; set; } = null!;

    /// <summary>
    /// Concurrency token - guards the read-then-update paths in
    /// IdempotencyService (e.g. reviving an expired row, completing an
    /// in-flight one) against two requests touching the same row at once.
    /// The very first "two inserts race" case is instead caught via the
    /// unique index throwing on the second INSERT, not this token.
    /// </summary>
    public byte[] RowVersion { get; set; } = null!;
}
