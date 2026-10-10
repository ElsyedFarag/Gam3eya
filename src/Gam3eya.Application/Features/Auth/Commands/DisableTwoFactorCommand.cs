using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Auth.Commands;

/// <summary>
/// Requires the current password (not just an active session) since turning
/// 2FA off is a security downgrade - the same reasoning as requiring a
/// password to change an email address on most platforms.
/// </summary>
public record DisableTwoFactorCommand(string Password) : IRequest<TwoFactorStatusResult>;

public class DisableTwoFactorCommandValidator : AbstractValidator<DisableTwoFactorCommand>
{
    public DisableTwoFactorCommandValidator()
    {
        RuleFor(x => x.Password).NotEmpty().WithMessage("كلمة المرور مطلوبة.");
    }
}

public class DisableTwoFactorCommandHandler
    : IRequestHandler<DisableTwoFactorCommand, TwoFactorStatusResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;

    public DisableTwoFactorCommandHandler(
        UserManager<ApplicationUser> userManager,
        ICurrentUserService currentUser)
    {
        _userManager = userManager;
        _currentUser = currentUser;
    }

    public async Task<TwoFactorStatusResult> Handle(
        DisableTwoFactorCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User", userId);

        if (!user.TwoFactorEnabled)
        {
            return new TwoFactorStatusResult(false);
        }

        var passwordIsValid = await _userManager.CheckPasswordAsync(user, request.Password);
        if (!passwordIsValid)
        {
            throw new UnauthorizedAccessException("كلمة المرور غير صحيحة.");
        }

        var hadAuthenticator = user.AuthenticatorEnabled;

        user.TwoFactorEnabled = false;
        user.AuthenticatorEnabled = false;
        await _userManager.UpdateAsync(user);

        if (hadAuthenticator)
        {
            // Rotate the secret and drop recovery codes so a re-enable
            // starts from scratch and an old authenticator entry is dead.
            await _userManager.ResetAuthenticatorKeyAsync(user);
            await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 0);
        }

        return new TwoFactorStatusResult(false);
    }
}
