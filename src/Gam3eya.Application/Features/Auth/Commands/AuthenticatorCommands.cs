using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Auth.Common;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Auth.Commands;

internal static class AuthenticatorConstants
{
    public const string Issuer = "Gam3eya";
    public const int RecoveryCodeCount = 10;
}

// ---------------------------------------------------------------- setup

/// <summary>
/// Step 1 of switching 2FA to an authenticator app: generates a fresh secret
/// and returns it (plus the otpauth:// URI for a QR code). Nothing is
/// switched on until <see cref="ConfirmAuthenticatorCommand"/> proves the
/// user's app produces valid codes. Re-entering the password is required
/// because this can replace an existing SMS second factor.
/// </summary>
public record SetupAuthenticatorCommand(string Password) : IRequest<SetupAuthenticatorResult>;

public record SetupAuthenticatorResult(string SharedKey, string OtpAuthUri);

public class SetupAuthenticatorCommandValidator : AbstractValidator<SetupAuthenticatorCommand>
{
    public SetupAuthenticatorCommandValidator()
    {
        RuleFor(x => x.Password).NotEmpty().WithMessage("كلمة المرور مطلوبة.");
    }
}

public class SetupAuthenticatorCommandHandler
    : IRequestHandler<SetupAuthenticatorCommand, SetupAuthenticatorResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;

    public SetupAuthenticatorCommandHandler(
        UserManager<ApplicationUser> userManager,
        ICurrentUserService currentUser)
    {
        _userManager = userManager;
        _currentUser = currentUser;
    }

    public async Task<SetupAuthenticatorResult> Handle(
        SetupAuthenticatorCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User", userId);

        if (user.AuthenticatorEnabled)
        {
            throw new ConflictException("تطبيق المصادقة مفعّل بالفعل على حسابك.");
        }

        if (!await _userManager.CheckPasswordAsync(user, request.Password))
        {
            throw new UnauthorizedAccessException("كلمة المرور غير صحيحة.");
        }

        // Always a brand-new secret: an abandoned earlier setup attempt must
        // not leave a usable key lying around.
        await _userManager.ResetAuthenticatorKeyAsync(user);
        var key = await _userManager.GetAuthenticatorKeyAsync(user)
            ?? throw new InvalidOperationException("Failed to generate an authenticator key.");

        var uri = BuildOtpAuthUri(user.Email ?? user.UserName ?? userId.ToString(), key);

        return new SetupAuthenticatorResult(FormatKey(key), uri);
    }

    private static string FormatKey(string key)
    {
        var parts = new List<string>();
        for (var i = 0; i < key.Length; i += 4)
        {
            parts.Add(key.Substring(i, Math.Min(4, key.Length - i)));
        }
        return string.Join(' ', parts).ToLowerInvariant();
    }

    private static string BuildOtpAuthUri(string account, string key)
    {
        var issuer = Uri.EscapeDataString(AuthenticatorConstants.Issuer);
        var label = Uri.EscapeDataString($"{AuthenticatorConstants.Issuer}:{account}");
        return $"otpauth://totp/{label}?secret={key}&issuer={issuer}&digits=6";
    }
}

// -------------------------------------------------------------- confirm

public record ConfirmAuthenticatorCommand(string Code) : IRequest<RecoveryCodesResult>;

/// <summary>Shown to the user exactly once - only Identity's hashed form is kept afterwards.</summary>
public record RecoveryCodesResult(IReadOnlyList<string> RecoveryCodes);

public class ConfirmAuthenticatorCommandValidator : AbstractValidator<ConfirmAuthenticatorCommand>
{
    public ConfirmAuthenticatorCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("كود التحقق مطلوب.");
    }
}

public class ConfirmAuthenticatorCommandHandler
    : IRequestHandler<ConfirmAuthenticatorCommand, RecoveryCodesResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;
    private readonly IRefreshTokenService _refreshTokenService;
    private readonly IUnitOfWork _unitOfWork;

    public ConfirmAuthenticatorCommandHandler(
        UserManager<ApplicationUser> userManager,
        ICurrentUserService currentUser,
        IRefreshTokenService refreshTokenService,
        IUnitOfWork unitOfWork)
    {
        _userManager = userManager;
        _currentUser = currentUser;
        _refreshTokenService = refreshTokenService;
        _unitOfWork = unitOfWork;
    }

    public async Task<RecoveryCodesResult> Handle(
        ConfirmAuthenticatorCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User", userId);

        if (user.AuthenticatorEnabled)
        {
            throw new ConflictException("تطبيق المصادقة مفعّل بالفعل على حسابك.");
        }

        var code = request.Code.Replace(" ", string.Empty).Replace("-", string.Empty);

        var valid = await _userManager.VerifyTwoFactorTokenAsync(
            user, TokenOptions.DefaultAuthenticatorProvider, code);

        if (!valid)
        {
            throw new UnauthorizedAccessException("كود التحقق غير صحيح أو منتهي الصلاحية.");
        }

        user.TwoFactorEnabled = true;
        user.AuthenticatorEnabled = true;
        await _userManager.UpdateAsync(user);

        var codes = (await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(
            user, AuthenticatorConstants.RecoveryCodeCount))?.ToList() ?? new List<string>();

        await AuthAuditLogger.LogAsync(
            _unitOfWork, _currentUser,
            action: "AuthenticatorEnabled",
            userId: userId,
            newValues: null,
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new RecoveryCodesResult(codes);
    }
}

// ------------------------------------------------- regenerate recovery

public record RegenerateRecoveryCodesCommand(string Password) : IRequest<RecoveryCodesResult>;

public class RegenerateRecoveryCodesCommandValidator : AbstractValidator<RegenerateRecoveryCodesCommand>
{
    public RegenerateRecoveryCodesCommandValidator()
    {
        RuleFor(x => x.Password).NotEmpty().WithMessage("كلمة المرور مطلوبة.");
    }
}

public class RegenerateRecoveryCodesCommandHandler
    : IRequestHandler<RegenerateRecoveryCodesCommand, RecoveryCodesResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public RegenerateRecoveryCodesCommandHandler(
        UserManager<ApplicationUser> userManager,
        ICurrentUserService currentUser,
        IUnitOfWork unitOfWork)
    {
        _userManager = userManager;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<RecoveryCodesResult> Handle(
        RegenerateRecoveryCodesCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User", userId);

        if (!user.AuthenticatorEnabled)
        {
            throw new ConflictException("فعّل تطبيق المصادقة الأول.");
        }

        if (!await _userManager.CheckPasswordAsync(user, request.Password))
        {
            throw new UnauthorizedAccessException("كلمة المرور غير صحيحة.");
        }

        var codes = (await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(
            user, AuthenticatorConstants.RecoveryCodeCount))?.ToList() ?? new List<string>();

        await AuthAuditLogger.LogAsync(
            _unitOfWork, _currentUser,
            action: "RecoveryCodesRegenerated",
            userId: userId,
            newValues: null,
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new RecoveryCodesResult(codes);
    }
}
