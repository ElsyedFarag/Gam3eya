namespace Gam3eya.Application.Common.Interfaces;

public enum IdempotencyOutcome
{
    /// <summary>No prior attempt with this key exists (or it expired) - a new reservation was created, proceed with the request.</summary>
    Started,

    /// <summary>An earlier attempt with this exact key + body already completed - replay its cached response, do not run the request again.</summary>
    Replayed,

    /// <summary>This key was already used for a request with a different body - a client bug, not a legitimate retry.</summary>
    KeyReusedWithDifferentPayload,

    /// <summary>An earlier attempt with this exact key + body is still executing - tell the caller to back off and retry shortly instead of racing it.</summary>
    RequestInProgress
}

/// <summary>Result of reserving (or replaying) an Idempotency-Key.</summary>
public record IdempotencyReservation(
    IdempotencyOutcome Outcome,
    Guid RecordId,
    int? ResponseStatusCode = null,
    string? ResponseBody = null,
    string? ResponseContentType = null);

/// <summary>
/// Makes a state-changing endpoint safe to retry: a client that resends
/// the same request (double-tap, timeout-triggered retry, proxy replay)
/// with the same Idempotency-Key gets back the original result instead of
/// the side effect happening twice. See
/// <c>Gam3eya.API.Common.IdempotentAttribute</c> for how this is wired
/// into the request pipeline.
/// </summary>
public interface IIdempotencyService
{
    /// <summary>
    /// Attempts to reserve <paramref name="key"/> for this
    /// user/endpoint/body. Must be called - and its outcome checked -
    /// before the underlying command runs.
    /// </summary>
    Task<IdempotencyReservation> TryStartAsync(
        string key,
        string httpMethod,
        string requestPath,
        Guid userId,
        string requestBodyHash,
        CancellationToken cancellationToken = default);

    /// <summary>Caches the final response of a successful (2xx) request against its reservation, so future retries can replay it.</summary>
    Task CompleteAsync(
        Guid recordId,
        int statusCode,
        string responseBody,
        string contentType,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Releases a reservation that did not end in a cacheable success
    /// (validation error, exception, business conflict, etc.) so the same
    /// key can legitimately be retried once the underlying problem is
    /// fixed, instead of being permanently stuck as "in progress".
    /// </summary>
    Task AbandonAsync(Guid recordId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes reservations whose <c>ExpiresAt</c> has already passed -
    /// once a key is expired, <see cref="TryStartAsync"/> treats it as
    /// reusable/gone anyway (see the Revive path), so the row is pure
    /// housekeeping at that point. Without this running periodically, a
    /// row accumulates for every successful state-changing request
    /// forever, since a completed key that's never reused by the same
    /// client has nothing else that would ever remove it.
    /// </summary>
    /// <returns>The number of rows deleted, for logging.</returns>
    Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default);
}
