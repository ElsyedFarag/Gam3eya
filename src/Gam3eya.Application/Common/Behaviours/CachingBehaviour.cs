using System.Text.Json;
using Gam3eya.Application.Common.Interfaces;
using MediatR;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Application.Common.Behaviours;

/// <summary>
/// Short-circuits the pipeline with a cached result for any request that
/// implements <see cref="ICacheableQuery"/> - every other command/query
/// in the app (everything that doesn't implement it) passes straight
/// through the `is ICacheableQuery` check with no behavior change,
/// exactly like <see cref="ValidationBehaviour{TRequest,TResponse}"/>
/// already does for requests with no registered validator.
/// </summary>
public class CachingBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IDistributedCache _cache;
    private readonly ILogger<CachingBehaviour<TRequest, TResponse>> _logger;

    public CachingBehaviour(IDistributedCache cache, ILogger<CachingBehaviour<TRequest, TResponse>> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (request is not ICacheableQuery cacheable)
        {
            return await next(cancellationToken);
        }

        var cachedResponse = await TryGetAsync(cacheable.CacheKey, cancellationToken);

        if (cachedResponse is not null)
        {
            return cachedResponse;
        }

        var response = await next(cancellationToken);

        await TrySetAsync(cacheable.CacheKey, response, cacheable.CacheDuration, cancellationToken);

        return response;
    }

    private async Task<TResponse?> TryGetAsync(string cacheKey, CancellationToken cancellationToken)
    {
        try
        {
            var cached = await _cache.GetStringAsync(cacheKey, cancellationToken);

            return cached is null
                ? default
                : JsonSerializer.Deserialize<TResponse>(cached);
        }
        catch (Exception ex)
        {
            // Redis being briefly unreachable (or a corrupt cached
            // entry) should degrade to "no caching", never take the
            // whole request down with it - a cache is a performance
            // optimization here, not something the app's correctness
            // depends on.
            _logger.LogWarning(ex, "Cache read failed for key {CacheKey}; falling back to source.", cacheKey);
            return default;
        }
    }

    private async Task TrySetAsync(
        string cacheKey,
        TResponse response,
        TimeSpan duration,
        CancellationToken cancellationToken)
    {
        try
        {
            await _cache.SetStringAsync(
                cacheKey,
                JsonSerializer.Serialize(response),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = duration },
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Cache write failed for key {CacheKey}.", cacheKey);
        }
    }
}
