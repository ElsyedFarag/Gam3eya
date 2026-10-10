using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Auth.Commands;

/// <summary>
/// Re-sends the phone OTP for the inline verification step on the
/// registration page (see VerifyRegistrationPhoneCommand for why this is
/// identified by <see cref="UserId"/> rather than an authenticated
/// caller: no session exists yet at this point). Always targets the
/// phone number captured at registration - unlike the authenticated
/// RequestPhoneVerificationCommand, this step doesn't support switching
/// to a different number; that's only offered later, from the profile
/// page, once the account actually has a session.
/// </summary>
public record ResendRegistrationPhoneOtpCommand(Guid UserId)
    : IRequest<RequestPhoneVerificationResult>;

public class ResendRegistrationPhoneOtpCommandHandler
    : IRequestHandler<ResendRegistrationPhoneOtpCommand, RequestPhoneVerificationResult>
{
    // Same cooldown/reasoning as RequestPhoneVerificationCommandHandler -
    // each send is a real SMS cost and an abuse vector.
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IMessagingService _messagingService;

    public ResendRegistrationPhoneOtpCommandHandler(
        UserManager<ApplicationUser> userManager,
        IMessagingService messagingService)
    {
        _userManager = userManager;
        _messagingService = messagingService;
    }

    public async Task<RequestPhoneVerificationResult> Handle(
        ResendRegistrationPhoneOtpCommand request,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByIdAsync(request.UserId.ToString())
            ?? throw new NotFoundException("User", request.UserId);

        var targetPhone = user.PhoneNumber;

        if (string.IsNullOrWhiteSpace(targetPhone))
        {
            throw new ValidationException(
                "لا يوجد رقم هاتف لتوثيقه - برجاء إدخال رقم أولًا.");
        }

        if (user.PhoneNumberConfirmed)
        {
            // Nothing to do - re-sending a code for an already-confirmed
            // number would just be noise (and a needless SMS cost).
            return new RequestPhoneVerificationResult(MaskPhoneNumber(targetPhone));
        }

        var now = DateTime.UtcNow;
        if (user.PhoneVerificationLastSentAt is { } lastSentAt
            && now - lastSentAt < ResendCooldown)
        {
            var remainingSeconds = (int)Math.Ceiling((ResendCooldown - (now - lastSentAt)).TotalSeconds);
            throw new ConflictException($"برجاء الانتظار {remainingSeconds} ثانية قبل طلب كود جديد.");
        }

        var otp = await _userManager.GenerateChangePhoneNumberTokenAsync(user, targetPhone);

        var sendResult = await _messagingService.SendSmsAsync(
            targetPhone,
            $"كود التحقق الخاص بك في Gam3eya هو: {otp}. صالح لدقائق قليلة فقط - لا تشاركه مع أحد.",
            cancellationToken);

        if (!sendResult.Success)
        {
            throw new InvalidOperationException(
                "تعذر إرسال كود التحقق حاليًا. برجاء المحاولة لاحقًا.");
        }

        user.PhoneVerificationLastSentAt = now;
        await _userManager.UpdateAsync(user);

        return new RequestPhoneVerificationResult(MaskPhoneNumber(targetPhone));
    }

    /// <summary>Keeps only the last 4 digits visible, e.g. "+201********890" - enough for the user to recognize their own number in a UI without fully echoing it back.</summary>
    private static string MaskPhoneNumber(string phoneNumber)
    {
        if (phoneNumber.Length <= 4)
        {
            return phoneNumber;
        }

        var visibleSuffix = phoneNumber[^4..];
        return new string('*', phoneNumber.Length - 4) + visibleSuffix;
    }
}
