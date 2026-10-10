namespace Gam3eya.Application.Common.Interfaces;

/// <summary>
/// Opt-in marker for a query whose result <c>CachingBehaviour</c> should
/// store in the distributed cache (Redis in production, an in-process
/// fallback otherwise - see <c>AddInfrastructure</c>), keyed by
/// <see cref="CacheKey"/>.
///
/// ONLY implement this on a query whose result is identical for every
/// caller - e.g. <c>GetPlansQuery</c>'s public pricing list.
/// <see cref="CacheKey"/> is computed purely from the request's own
/// property values with no access to <c>ICurrentUserService</c>, so a
/// query whose actual result varies by caller (role, group membership,
/// balance, ...) but doesn't encode that in <see cref="CacheKey"/> would
/// serve one user's data to another - a real information-leak bug, not
/// just a staleness one. A query that legitimately needs per-caller
/// caching must fold the identifying value already present on the
/// request itself (e.g. a <c>GroupId</c>) into <see cref="CacheKey"/>;
/// never implement this on a query whose only notion of "who's asking"
/// comes from an injected service the cache key can't see.
/// </summary>
public interface ICacheableQuery
{
    /// <summary>
    /// Unique key this result is stored/looked up under. Must fully
    /// capture everything the result depends on - two requests that can
    /// legitimately return different data must never produce the same
    /// key.
    /// </summary>
    string CacheKey { get; }

    /// <summary>How long a cached result is served before the next request re-fetches it.</summary>
    TimeSpan CacheDuration { get; }
}
