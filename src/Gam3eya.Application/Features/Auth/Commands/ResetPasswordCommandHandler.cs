using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Auth.Commands;

public record ResetPasswordCommand(
    string UserId,
    string Token,
    string NewPassword,
    string ConfirmPassword
) : IRequest<ResetPasswordResult>;

public record ResetPasswordResult(bool Success);

public class ResetPasswordCommandHandler
    : IRequestHandler<ResetPasswordCommand, ResetPasswordResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IRefreshTokenService _refreshTokenService;

    public ResetPasswordCommandHandler(
        UserManager<ApplicationUser> userManager,
        IRefreshTokenService refreshTokenService)
    {
        _userManager = userManager;
        _refreshTokenService = refreshTokenService;
    }

    public async Task<ResetPasswordResult> Handle(
        ResetPasswordCommand request,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByIdAsync(request.UserId);

        if (user is null)
        {
            throw new NotFoundException("User", request.UserId);
        }

        var result = await _userManager.ResetPasswordAsync(
            user,
            request.Token,
            request.NewPassword);

        if (!result.Succeeded)
        {
            var errors = result.Errors
                .GroupBy(x => x.Code)
                .ToDictionary(
                    x => x.Key,
                    x => x
                        .Select(e => e.Description)
                        .ToArray());

            throw new ValidationException(errors);
        }

        // A leaked password could have been used to grab a valid refresh
        // token already, so every existing session is invalidated once the
        // password changes.
        await _refreshTokenService.RevokeAllActiveForUserAsync(
            user.Id,
            revokedByIp: null,
            reasonRevoked: "Password was reset",
            cancellationToken);

        return new ResetPasswordResult(true);
    }
}
