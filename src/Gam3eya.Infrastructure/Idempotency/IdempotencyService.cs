using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using Gam3eya.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Infrastructure.Idempotency;

/// <inheritdoc cref="IIdempotencyService" />
public class IdempotencyService : IIdempotencyService
{
    // Long enough that a client's retry logic (mobile app losing
    // connectivity, a proxy timing out and re-sending) will still land
    // inside the window, short enough that the table doesn't grow forever.
    private static readonly TimeSpan KeyLifetime = TimeSpan.FromHours(24);

    // Guards against a reservation that crashed before ever reaching
    // Complete/Abandon (e.g. the process was killed mid-request) - without
    // this, that key would look "in progress" forever and the caller could
    // never legitimately retry it.
    private static readonly TimeSpan InProgressStaleAfter = TimeSpan.FromMinutes(2);

    private const int UniqueConstraintViolation = 2627;
    private const int UniqueIndexViolation = 2601;

    private readonly Gam3eyaDbContext _dbContext;
    private readonly ILogger<IdempotencyService> _logger;

    public IdempotencyService(Gam3eyaDbContext dbContext, ILogger<IdempotencyService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<IdempotencyReservation> TryStartAsync(
        string key,
        string httpMethod,
        string requestPath,
        Guid userId,
        string requestBodyHash,
        CancellationToken cancellationToken = default)
    {
        var existing = await _dbContext.IdempotencyKeys.SingleOrDefaultAsync(
            k => k.UserId == userId
                 && k.HttpMethod == httpMethod
                 && k.RequestPath == requestPath
                 && k.Key == key,
            cancellationToken);

        if (existing is null)
        {
            return await InsertNewAsync(key, httpMethod, requestPath, userId, requestBodyHash, cancellationToken);
        }

        var now = DateTime.UtcNow;

        if (existing.ExpiresAt <= now)
        {
            // Expired - the key belongs to the caller again, treat this as
            // a brand-new attempt instead of permanently blocking a value
            // they're entitled to reuse.
            return await ReviveAsync(existing, requestBodyHash, now, cancellationToken);
        }

        if (existing.RequestBodyHash != requestBodyHash)
        {
            return new IdempotencyReservation(IdempotencyOutcome.KeyReusedWithDifferentPayload, existing.Id);
        }

        if (existing.Status == IdempotencyKeyStatus.Completed)
        {
            return new IdempotencyReservation(
                IdempotencyOutcome.Replayed,
                existing.Id,
                existing.ResponseStatusCode,
                existing.ResponseBody,
                existing.ResponseContentType);
        }

        // Still InProgress and not stale - a genuine concurrent/duplicate
        // attempt racing the original one. Don't run it a second time.
        if (existing.CreatedAt.Add(InProgressStaleAfter) > now)
        {
            return new IdempotencyReservation(IdempotencyOutcome.RequestInProgress, existing.Id);
        }

        // Stale InProgress row (the original attempt almost certainly
        // crashed) - safe to let this attempt take it over.
        return await ReviveAsync(existing, requestBodyHash, now, cancellationToken);
    }

    public async Task CompleteAsync(
        Guid recordId,
        int statusCode,
        string responseBody,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var record = await _dbContext.IdempotencyKeys.FindAsync(new object?[] { recordId }, cancellationToken);
        if (record is null)
        {
            // Row is gone (e.g. cleaned up concurrently) - nothing to
            // cache against. Not fatal: the caller's own response was
            // already produced correctly, only replay-on-retry is lost.
            return;
        }

        record.Status = IdempotencyKeyStatus.Completed;
        record.ResponseStatusCode = statusCode;
        record.ResponseBody = responseBody;
        record.ResponseContentType = contentType;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(
                ex,
                "Could not persist idempotency completion for {RecordId} - a concurrent writer touched it first.",
                recordId);
        }
    }

    public async Task AbandonAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        var record = await _dbContext.IdempotencyKeys.FindAsync(new object?[] { recordId }, cancellationToken);
        if (record is null)
        {
            return;
        }

        _dbContext.IdempotencyKeys.Remove(record);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Already gone, or someone else is mutating it right now -
            // either way there's nothing left for this call to abandon.
        }
    }

    public async Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default)
    {
        // ExecuteDeleteAsync issues a single DELETE ... WHERE statement
        // rather than loading every expired row into memory first - this
        // table can grow into the millions over the lifetime of a
        // long-running deployment (one row per successful state-changing
        // request), so a client-side .Remove() loop would be needlessly
        // expensive here.
        return await _dbContext.IdempotencyKeys
            .Where(k => k.ExpiresAt <= DateTime.UtcNow)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private async Task<IdempotencyReservation> InsertNewAsync(
        string key,
        string httpMethod,
        string requestPath,
        Guid userId,
        string requestBodyHash,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        var record = new IdempotencyKey
        {
            Key = key,
            HttpMethod = httpMethod,
            RequestPath = requestPath,
            UserId = userId,
            RequestBodyHash = requestBodyHash,
            Status = IdempotencyKeyStatus.InProgress,
            CreatedAt = now,
            ExpiresAt = now.Add(KeyLifetime),
        };

        _dbContext.IdempotencyKeys.Add(record);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return new IdempotencyReservation(IdempotencyOutcome.Started, record.Id);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            // Lost the race to a concurrent request with the exact same
            // key/user/endpoint - the unique index is what actually
            // prevents the underlying command from running twice; this
            // just turns that race into a clean "in progress" response
            // instead of a 500.
            _dbContext.Entry(record).State = EntityState.Detached;

            var concurrent = await _dbContext.IdempotencyKeys.SingleAsync(
                k => k.UserId == userId && k.HttpMethod == httpMethod && k.RequestPath == requestPath && k.Key == key,
                cancellationToken);

            return new IdempotencyReservation(IdempotencyOutcome.RequestInProgress, concurrent.Id);
        }
    }

    private async Task<IdempotencyReservation> ReviveAsync(
        IdempotencyKey existing,
        string requestBodyHash,
        DateTime now,
        CancellationToken cancellationToken)
    {
        existing.RequestBodyHash = requestBodyHash;
        existing.Status = IdempotencyKeyStatus.InProgress;
        existing.ResponseStatusCode = null;
        existing.ResponseBody = null;
        existing.ResponseContentType = null;
        existing.CreatedAt = now;
        existing.ExpiresAt = now.Add(KeyLifetime);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return new IdempotencyReservation(IdempotencyOutcome.Started, existing.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else revived/updated it in the same instant - treat
            // this attempt as the loser rather than risk two commands
            // running for what the DB now thinks is one reservation.
            return new IdempotencyReservation(IdempotencyOutcome.RequestInProgress, existing.Id);
        }
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        return ex.InnerException is SqlException sqlEx
               && (sqlEx.Number == UniqueConstraintViolation || sqlEx.Number == UniqueIndexViolation);
    }
}
