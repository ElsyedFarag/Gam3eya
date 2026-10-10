using Gam3eya.Application.Common.Interfaces;
using MediatR;

namespace Gam3eya.Application.Features.Auth.Queries;

/// <param name="CurrentRefreshToken">
/// The caller's own refresh token (sent by the client in the
/// <c>X-Refresh-Token</c> header). Only used to flag which row is "this
/// device" - it is hashed and compared, never stored or logged.
/// </param>
public record GetMySessionsQuery(string? CurrentRefreshToken = null)
    : IRequest<IReadOnlyList<SessionDto>>;

public record SessionDto(
    Guid Id,
    string DeviceLabel,
    string? IpAddress,
    DateTime SignedInAt,
    DateTime LastActiveAt,
    DateTime ExpiresAt,
    bool IsCurrent);

public class GetMySessionsQueryHandler
    : IRequestHandler<GetMySessionsQuery, IReadOnlyList<SessionDto>>
{
    private readonly IRefreshTokenService _refreshTokenService;
    private readonly ICurrentUserService _currentUser;

    public GetMySessionsQueryHandler(
        IRefreshTokenService refreshTokenService,
        ICurrentUserService currentUser)
    {
        _refreshTokenService = refreshTokenService;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<SessionDto>> Handle(
        GetMySessionsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var tokens = await _refreshTokenService.ListActiveForUserAsync(userId, cancellationToken);

        var currentHash = string.IsNullOrWhiteSpace(request.CurrentRefreshToken)
            ? null
            : _refreshTokenService.ComputeHash(request.CurrentRefreshToken);

        return tokens
            .Select(t => new SessionDto(
                Id: t.Id,
                DeviceLabel: t.DeviceLabel ?? "جهاز غير معروف",
                IpAddress: t.CreatedByIp,
                SignedInAt: t.SessionStartedAt ?? t.CreatedAt,
                // The token is rotated on every refresh, so its creation
                // time is the device's most recent activity.
                LastActiveAt: t.CreatedAt,
                ExpiresAt: t.ExpiresAt,
                IsCurrent: currentHash is not null
                           && string.Equals(t.TokenHash, currentHash, StringComparison.Ordinal)))
            .OrderByDescending(s => s.IsCurrent)
            .ThenByDescending(s => s.LastActiveAt)
            .ToList();
    }
}
