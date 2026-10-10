using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Group.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.FeatureFlags.Queries;

/// <summary>Every flag evaluated for the caller: <c>{ "instant-payouts": true, ... }</c>.</summary>
public record GetMyFeatureFlagsQuery : IRequest<IReadOnlyDictionary<string, bool>>;

public class GetMyFeatureFlagsQueryHandler
    : IRequestHandler<GetMyFeatureFlagsQuery, IReadOnlyDictionary<string, bool>>
{
    private readonly IFeatureFlagService _flags;

    public GetMyFeatureFlagsQueryHandler(IFeatureFlagService flags)
    {
        _flags = flags;
    }

    public Task<IReadOnlyDictionary<string, bool>> Handle(
        GetMyFeatureFlagsQuery request,
        CancellationToken cancellationToken) =>
        _flags.GetAllForCurrentUserAsync(cancellationToken);
}

public record FeatureFlagResponse(
    Guid Id,
    string Key,
    string? Description,
    bool IsEnabled,
    int RolloutPercentage,
    bool AdminsOnly,
    DateTime? UpdatedAt);

/// <summary>The raw configuration of every flag, for the admin screen.</summary>
public record GetFeatureFlagsAdminQuery : IRequest<IReadOnlyList<FeatureFlagResponse>>;

public class GetFeatureFlagsAdminQueryHandler
    : IRequestHandler<GetFeatureFlagsAdminQuery, IReadOnlyList<FeatureFlagResponse>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public GetFeatureFlagsAdminQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<FeatureFlagResponse>> Handle(
        GetFeatureFlagsAdminQuery request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.HasPermission(Permissions.FeatureFlagsView))
        {
            throw new UnauthorizedAccessException("Feature flags are restricted to administrators.");
        }

        return await _unitOfWork.Repository<Domain.Entities.FeatureFlag>()
            .Query().AsNoTracking()
            .OrderBy(f => f.Key)
            .Select(f => new FeatureFlagResponse(
                f.Id, f.Key, f.Description, f.IsEnabled, f.RolloutPercentage, f.AdminsOnly, f.UpdatedAt ?? f.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}
