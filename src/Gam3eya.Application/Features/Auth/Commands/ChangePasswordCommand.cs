using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;
using ValidationException = Gam3eya.Application.Common.Exceptions.ValidationException;

namespace Gam3eya.Application.Features.Auth.Commands;

/// <summary>
/// Changes the password for the currently authenticated user - distinct
/// from the forgot/reset-password flow, which is for someone locked out
/// with no active session. Requires the current password so a hijacked
/// but still-logged-in session can't lock the real owner out by silently
/// swapping the password, the same reasoning as <see cref="DisableTwoFactorCommand"/>.
/// </summary>
public record ChangePasswordCommand(
    string CurrentPassword,
    string NewPassword,
    string ConfirmPassword,
    string? IpAddress = null
) : IRequest<ChangePasswordResult>;

public record ChangePasswordResult(bool Success);

public class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty().WithMessage("كلمة المرور الحالية مطلوبة.");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("كلمة المرور الجديدة مطلوبة.")
            .MinimumLength(8).WithMessage("كلمة المرور يجب أن تكون 8 أحرف على الأقل.")
            .Matches("[A-Z]").WithMessage("كلمة المرور يجب أن تحتوي على حرف كبير واحد على الأقل.")
            .Matches("[a-z]").WithMessage("كلمة المرور يجب أن تحتوي على حرف صغير واحد على الأقل.")
            .Matches("[0-9]").WithMessage("كلمة المرور يجب أن تحتوي على رقم واحد على الأقل.")
            .NotEqual(x => x.CurrentPassword)
                .WithMessage("كلمة المرور الجديدة يجب أن تختلف عن الحالية.");

        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.NewPassword).WithMessage("كلمتا المرور غير متطابقتين.");
    }
}

public class ChangePasswordCommandHandler
    : IRequestHandler<ChangePasswordCommand, ChangePasswordResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;
    private readonly IRefreshTokenService _refreshTokenService;

    public ChangePasswordCommandHandler(
        UserManager<ApplicationUser> userManager,
        ICurrentUserService currentUser,
        IRefreshTokenService refreshTokenService)
    {
        _userManager = userManager;
        _currentUser = currentUser;
        _refreshTokenService = refreshTokenService;
    }

    public async Task<ChangePasswordResult> Handle(
        ChangePasswordCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User", userId);

        var changeResult = await _userManager.ChangePasswordAsync(
            user,
            request.CurrentPassword,
            request.NewPassword);

        if (!changeResult.Succeeded)
        {
            // A wrong current password comes back from Identity as a
            // PasswordMismatch error alongside the same generic
            // IdentityResult shape as any other failure - surfacing it as
            // 401 (rather than folding it into the 400 ValidationException
            // below) mirrors how DisableTwoFactorCommand treats the same
            // situation, and lets the client tell "you got the current
            // password wrong" apart from "your new password is too weak".
            if (changeResult.Errors.Any(e => e.Code == "PasswordMismatch"))
            {
                throw new UnauthorizedAccessException("كلمة المرور الحالية غير صحيحة.");
            }

            var errors = changeResult.Errors
                .GroupBy(x => x.Code)
                .ToDictionary(
                    x => x.Key,
                    x => x
                        .Select(e => e.Description)
                        .ToArray());

            throw new ValidationException(errors);
        }

        // Same reasoning as ResetPasswordCommandHandler: a leaked password
        // could have been used to grab a valid refresh token already, so
        // every existing session (including this one's refresh token) is
        // invalidated once the password changes.
        await _refreshTokenService.RevokeAllActiveForUserAsync(
            user.Id,
            revokedByIp: request.IpAddress,
            reasonRevoked: "Password was changed",
            cancellationToken);

        return new ChangePasswordResult(true);
    }
}
