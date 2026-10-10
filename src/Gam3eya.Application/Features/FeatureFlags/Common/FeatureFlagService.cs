using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.FeatureFlags.Common;

/// <summary>
/// Process-wide snapshot of all flags, refreshed at most every TTL (30 s).
/// Flags are read on nearly every request but edited rarely, so one tiny
/// query per half-minute beats one per request. With several API instances an
/// edit becomes visible everywhere within the TTL (the instance that handled
/// the edit sees it immediately).
/// </summary>
public sealed class FeatureFlagSnapshotCache
{
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile IReadOnlyList<FeatureFlagRule>? _rules;
    private DateTime _loadedAtUtc;

    public async Task<IReadOnlyList<FeatureFlagRule>> GetAsync(
        Func<CancellationToken, Task<IReadOnlyList<FeatureFlagRule>>> loader,
        CancellationToken cancellationToken)
    {
        if (_rules is { } fresh && DateTime.UtcNow - _loadedAtUtc < Ttl)
        {
            return fresh;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            // Another request may have refreshed while we waited.
            if (_rules is { } again && DateTime.UtcNow - _loadedAtUtc < Ttl)
            {
                return again;
            }

            var loaded = await loader(cancellationToken);
            _rules = loaded;
            _loadedAtUtc = DateTime.UtcNow;
            return loaded;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Invalidate() => _rules = null;
}

public sealed class FeatureFlagService : IFeatureFlagService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly FeatureFlagSnapshotCache _cache;

    public FeatureFlagService(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        FeatureFlagSnapshotCache cache)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _cache = cache;
    }

    public async Task<bool> IsEnabledAsync(
        string key,
        bool defaultValue = false,
        CancellationToken cancellationToken = default)
    {
        var rules = await LoadAsync(cancellationToken);
        var rule = rules.FirstOrDefault(r => string.Equals(r.Key, key, StringComparison.Ordinal));

        return rule is null
            ? defaultValue
            : FeatureFlagEvaluator.IsEnabledFor(
                rule, _currentUser.UserId, GroupAuthorizationGuard.IsGlobalAdmin(_currentUser));
    }

    public async Task<IReadOnlyDictionary<string, bool>> GetAllForCurrentUserAsync(
        CancellationToken cancellationToken = default)
    {
        var rules = await LoadAsync(cancellationToken);
        var userId = _currentUser.UserId;
        var isAdmin = GroupAuthorizationGuard.IsGlobalAdmin(_currentUser);

        return rules.ToDictionary(r => r.Key, r => FeatureFlagEvaluator.IsEnabledFor(r, userId, isAdmin));
    }

    public void Invalidate() => _cache.Invalidate();

    private Task<IReadOnlyList<FeatureFlagRule>> LoadAsync(CancellationToken cancellationToken) =>
        _cache.GetAsync(async ct =>
        {
            var rows = await _unitOfWork.Repository<Domain.Entities.FeatureFlag>()
                .Query().AsNoTracking()
                .Select(f => new FeatureFlagRule(f.Key, f.IsEnabled, f.RolloutPercentage, f.AdminsOnly))
                .ToListAsync(ct);

            return (IReadOnlyList<FeatureFlagRule>)rows;
        }, cancellationToken);
}

public static class FeatureFlagServiceExtensions
{
    /// <summary>Gate a code path: throws a 403 (via ExceptionHandlingMiddleware) when the flag is off for this user.</summary>
    public static async Task RequireAsync(
        this IFeatureFlagService flags,
        string key,
        CancellationToken cancellationToken = default)
    {
        if (!await flags.IsEnabledAsync(key, defaultValue: false, cancellationToken))
        {
            throw new ForbiddenException("هذه الميزة غير متاحة حاليًا لحسابك.");
        }
    }
}
