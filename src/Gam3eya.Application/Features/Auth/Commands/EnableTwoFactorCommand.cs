using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Helpers;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Auth.Dtos;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Auth.Commands;

/// <summary>
/// Step 1 of turning 2FA on: sends an OTP to the account's already-confirmed
/// phone number. Nothing changes on the account until the code is confirmed
/// via <see cref="ConfirmEnableTwoFactorCommand"/> - this just proves the
/// caller currently controls that phone before making it load-bearing for
/// every future login.
/// </summary>
public record EnableTwoFactorCommand : IRequest<RequestPhoneVerificationResult>;

public class EnableTwoFactorCommandHandler
    : IRequestHandler<EnableTwoFactorCommand, RequestPhoneVerificationResult>
{
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;
    private readonly IMessagingService _messagingService;

    public EnableTwoFactorCommandHandler(
        UserManager<ApplicationUser> userManager,
        ICurrentUserService currentUser,
        IMessagingService messagingService)
    {
        _userManager = userManager;
        _currentUser = currentUser;
        _messagingService = messagingService;
    }

    public async Task<RequestPhoneVerificationResult> Handle(
        EnableTwoFactorCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User", userId);

        if (user.TwoFactorEnabled)
        {
            throw new ConflictException("المصادقة الثنائية مفعّلة بالفعل على حسابك.");
        }

        if (!user.PhoneNumberConfirmed || string.IsNullOrWhiteSpace(user.PhoneNumber))
        {
            throw new ValidationException(
                "لازم توثّق رقم هاتفك الأول قبل تفعيل المصادقة الثنائية.");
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
            $"كود تفعيل المصادقة الثنائية في Gam3eya هو: {otp}. صالح لدقائق قليلة فقط - لا تشاركه مع أحد.",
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
