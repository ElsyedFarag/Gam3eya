using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using MediatR;

namespace Gam3eya.Application.Features.Auth.Commands;

public record LogoutCommand(
    string RefreshToken,
    Guid? CurrentUserId = null,
    string? IpAddress = null
) : IRequest<LogoutResult>;

public record LogoutResult(bool Success);

public class LogoutCommandHandler : IRequestHandler<LogoutCommand, LogoutResult>
{
    private readonly IRefreshTokenService _refreshTokenService;

    public LogoutCommandHandler(IRefreshTokenService refreshTokenService)
    {
        _refreshTokenService = refreshTokenService;
    }

    public async Task<LogoutResult> Handle(
        LogoutCommand request,
        CancellationToken cancellationToken)
    {
        var storedToken = await _refreshTokenService.GetActiveAsync(
            request.RefreshToken,
            cancellationToken);

        // Logging out is idempotent: a token that is already gone/expired/
        // revoked still counts as a successful logout from the caller's
        // point of view.
        if (storedToken is null)
        {
            return new LogoutResult(true);
        }

        if (request.CurrentUserId.HasValue &&
            storedToken.UserId != request.CurrentUserId.Value)
        {
            throw new ForbiddenException(
                "You are not allowed to revoke this token.");
        }

        await _refreshTokenService.RevokeAsync(
            storedToken,
            request.IpAddress,
            reasonRevoked: "User logged out",
            replacedByToken: null,
            cancellationToken);

        return new LogoutResult(true);
    }
}
