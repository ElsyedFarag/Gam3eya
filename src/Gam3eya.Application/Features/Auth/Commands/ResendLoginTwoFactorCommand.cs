using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Helpers;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Auth.Dtos;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Auth.Commands;

public record ResendLoginTwoFactorCommand(string ChallengeToken) : IRequest<RequestPhoneVerificationResult>;

public class ResendLoginTwoFactorCommandValidator : AbstractValidator<ResendLoginTwoFactorCommand>
{
    public ResendLoginTwoFactorCommandValidator()
    {
        RuleFor(x => x.ChallengeToken).NotEmpty();
    }
}

public class ResendLoginTwoFactorCommandHandler
    : IRequestHandler<ResendLoginTwoFactorCommand, RequestPhoneVerificationResult>
{
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtService _jwtService;
    private readonly IMessagingService _messagingService;

    public ResendLoginTwoFactorCommandHandler(
        UserManager<ApplicationUser> userManager,
        IJwtService jwtService,
        IMessagingService messagingService)
    {
        _userManager = userManager;
        _jwtService = jwtService;
        _messagingService = messagingService;
    }

    public async Task<RequestPhoneVerificationResult> Handle(
        ResendLoginTwoFactorCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _jwtService.ValidateTwoFactorChallengeToken(request.ChallengeToken)
            ?? throw new UnauthorizedAccessException(
                "انتهت صلاحية جلسة التحقق - برجاء تسجيل الدخول مرة أخرى.");

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new UnauthorizedAccessException(
                "انتهت صلاحية جلسة التحقق - برجاء تسجيل الدخول مرة أخرى.");

        if (!user.IsActive || !user.TwoFactorEnabled)
        {
            throw new UnauthorizedAccessException(
                "انتهت صلاحية جلسة التحقق - برجاء تسجيل الدخول مرة أخرى.");
        }

        if (user.AuthenticatorEnabled)
        {
            throw new ConflictException(
                "حسابك مربوط بتطبيق المصادقة - افتح التطبيق وأدخل الكود الحالي.");
        }

        var now = DateTime.UtcNow;
        if (user.TwoFactorCodeLastSentAt is { } lastSentAt
            && now - lastSentAt < ResendCooldown)
        {
            var remainingSeconds = (int)Math.Ceiling((ResendCooldown - (now - lastSentAt)).TotalSeconds);
            throw new ConflictException($"برجاء الانتظار {remainingSeconds} ثانية قبل طلب كود جديد.");
        }

        var otp = await _userManager.GenerateTwoFactorTokenAsync(
            user,
            TokenOptions.DefaultPhoneProvider);

        var sendResult = await _messagingService.SendSmsAsync(
            user.PhoneNumber!,
            $"كود تسجيل الدخول الخاص بك في Gam3eya هو: {otp}. صالح لدقائق قليلة فقط - لا تشاركه مع أحد.",
            cancellationToken);

        if (!sendResult.Success)
        {
            throw new InvalidOperationException(
                "تعذر إرسال كود التحقق حاليًا. برجاء المحاولة لاحقًا.");
        }

        user.TwoFactorCodeLastSentAt = now;
        await _userManager.UpdateAsync(user);

        return new RequestPhoneVerificationResult(PhoneMasking.Mask(user.PhoneNumber!));
    }
}
