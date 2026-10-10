using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Auth.Common;
using MediatR;

namespace Gam3eya.Application.Features.Auth.Commands;

/// <summary>Signs out one specific device from the user's session list.</summary>
public record RevokeSessionCommand(Guid SessionId, string? IpAddress = null)
    : IRequest<RevokeSessionResult>;

public record RevokeSessionResult(bool Revoked);

public class RevokeSessionCommandHandler
    : IRequestHandler<RevokeSessionCommand, RevokeSessionResult>
{
    private readonly IRefreshTokenService _refreshTokenService;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public RevokeSessionCommandHandler(
        IRefreshTokenService refreshTokenService,
        ICurrentUserService currentUser,
        IUnitOfWork unitOfWork)
    {
        _refreshTokenService = refreshTokenService;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<RevokeSessionResult> Handle(
        RevokeSessionCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        // Scoped to the caller's own sessions - an id belonging to someone
        // else is indistinguishable from a non-existent one.
        var token = await _refreshTokenService.GetActiveByIdAsync(
            userId, request.SessionId, cancellationToken)
            ?? throw new NotFoundException("Session", request.SessionId);

        await _refreshTokenService.RevokeAsync(
            token,
            request.IpAddress ?? _currentUser.IpAddress,
            reasonRevoked: "Revoked by user from active sessions",
            replacedByToken: null,
            cancellationToken);

        await AuthAuditLogger.LogAsync(
            _unitOfWork, _currentUser,
            action: "SessionRevoked",
            userId: userId,
            newValues: new { SessionId = token.Id, token.DeviceLabel },
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new RevokeSessionResult(true);
    }
}

/// <summary>"Sign out everywhere else" - keeps the caller's own device.</summary>
public record RevokeOtherSessionsCommand(string? CurrentRefreshToken, string? IpAddress = null)
    : IRequest<RevokeOtherSessionsResult>;

public record RevokeOtherSessionsResult(int RevokedCount);

public class RevokeOtherSessionsCommandHandler
    : IRequestHandler<RevokeOtherSessionsCommand, RevokeOtherSessionsResult>
{
    private readonly IRefreshTokenService _refreshTokenService;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public RevokeOtherSessionsCommandHandler(
        IRefreshTokenService refreshTokenService,
        ICurrentUserService currentUser,
        IUnitOfWork unitOfWork)
    {
        _refreshTokenService = refreshTokenService;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<RevokeOtherSessionsResult> Handle(
        RevokeOtherSessionsCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var count = await _refreshTokenService.RevokeAllExceptAsync(
            userId,
            request.CurrentRefreshToken,
            request.IpAddress ?? _currentUser.IpAddress,
            reasonRevoked: "Signed out of other devices by user",
            cancellationToken);

        await AuthAuditLogger.LogAsync(
            _unitOfWork, _currentUser,
            action: "OtherSessionsRevoked",
            userId: userId,
            newValues: new { RevokedCount = count },
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new RevokeOtherSessionsResult(count);
    }
}
