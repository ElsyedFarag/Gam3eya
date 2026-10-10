using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Auth.Commands;

public record VerifyLoginTwoFactorCommand(
    string ChallengeToken,
    string Code,
    string? IpAddress = null
) : IRequest<LoginResult>;

public class VerifyLoginTwoFactorCommandValidator : AbstractValidator<VerifyLoginTwoFactorCommand>
{
    public VerifyLoginTwoFactorCommandValidator()
    {
        RuleFor(x => x.ChallengeToken).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().WithMessage("كود التحقق مطلوب.");
    }
}

public class VerifyLoginTwoFactorCommandHandler
    : IRequestHandler<VerifyLoginTwoFactorCommand, LoginResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtService _jwtService;
    private readonly IAuthSessionService _authSessionService;

    public VerifyLoginTwoFactorCommandHandler(
        UserManager<ApplicationUser> userManager,
        IJwtService jwtService,
        IAuthSessionService authSessionService)
    {
        _userManager = userManager;
        _jwtService = jwtService;
        _authSessionService = authSessionService;
    }

    public async Task<LoginResult> Handle(
        VerifyLoginTwoFactorCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _jwtService.ValidateTwoFactorChallengeToken(request.ChallengeToken)
            ?? throw new UnauthorizedAccessException(
                "انتهت صلاحية جلسة التحقق - برجاء تسجيل الدخول مرة أخرى.");

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new UnauthorizedAccessException(
                "انتهت صلاحية جلسة التحقق - برجاء تسجيل الدخول مرة أخرى.");

        if (!user.IsActive)
        {
            throw new ForbiddenException(
                "This account has been suspended. Please contact support.");
        }

        if (!user.TwoFactorEnabled)
        {
            // Account had 2FA turned off in the meantime (e.g. from another
            // tab) - the challenge is no longer meaningful.
            throw new UnauthorizedAccessException(
                "انتهت صلاحية جلسة التحقق - برجاء تسجيل الدخول مرة أخرى.");
        }

        if (user.AuthenticatorEnabled)
        {
            await VerifyAuthenticatorOrRecoveryCodeAsync(user, request.Code);
        }
        else
        {
            var isValidCode = await _userManager.VerifyTwoFactorTokenAsync(
                user,
                TokenOptions.DefaultPhoneProvider,
                request.Code);

            if (!isValidCode)
            {
                throw new UnauthorizedAccessException("كود التحقق غير صحيح أو منتهي الصلاحية.");
            }
        }

        return await _authSessionService.IssueSessionAsync(user, request.IpAddress, cancellationToken);
    }

    /// <summary>
    /// A 6-digit TOTP has only a million possibilities, so unlike the SMS
    /// path (single-use codes that expire in minutes) each wrong guess here
    /// counts toward the account lockout, on top of the per-IP rate limit.
    /// An 8+ character non-numeric input is treated as a recovery code.
    /// </summary>
    private async Task VerifyAuthenticatorOrRecoveryCodeAsync(ApplicationUser user, string rawCode)
    {
        if (await _userManager.IsLockedOutAsync(user))
        {
            throw new ForbiddenException(
                "This account is temporarily locked due to multiple failed login attempts. Please try again later.");
        }

        var code = rawCode.Replace(" ", string.Empty).Replace("-", string.Empty);

        var valid = code.Length == 6 && code.All(char.IsDigit)
            ? await _userManager.VerifyTwoFactorTokenAsync(
                user, TokenOptions.DefaultAuthenticatorProvider, code)
            : (await _userManager.RedeemTwoFactorRecoveryCodeAsync(user, rawCode.Trim())).Succeeded;

        if (!valid)
        {
            await _userManager.AccessFailedAsync(user);
            throw new UnauthorizedAccessException("كود التحقق غير صحيح أو منتهي الصلاحية.");
        }

        await _userManager.ResetAccessFailedCountAsync(user);
    }
}
