using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Auth.Commands;

/// <summary>
/// If <see cref="PhoneNumber"/> is omitted, verifies the caller's existing
/// PhoneNumber (set at registration). If provided, it's treated as
/// "verify/change to this number" - the same flow covers both first-time
/// verification and later changing a verified number to a new one, since
/// either way nothing is actually changed on the account until the code
/// coming back to <see cref="VerifyPhoneNumberCommand"/> proves the caller
/// controls that phone.
/// </summary>
public record RequestPhoneVerificationCommand(string? PhoneNumber) : IRequest<RequestPhoneVerificationResult>;

public record RequestPhoneVerificationResult(string MaskedPhoneNumber);

public class RequestPhoneVerificationCommandValidator : AbstractValidator<RequestPhoneVerificationCommand>
{
    public RequestPhoneVerificationCommandValidator()
    {
        // Same shape RegisterCommandValidator already enforces for
        // PhoneNumber, kept consistent since both ultimately populate the
        // same column.
        RuleFor(x => x.PhoneNumber)
            .Matches(@"^\+?[0-9]{7,15}$")
            .WithMessage("Phone number must be a valid number (7-15 digits, optional leading +).")
            .When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
    }
}

/// <summary>
/// Sends a 6-digit OTP via SMS using ASP.NET Core Identity's built-in
/// phone-change token provider (Rfc6238/TOTP-based, ~3 minute validity per
/// step) - deliberately not the WhatsApp/SMS outbox used for ordinary
/// notifications (<see cref="Gam3eya.Application.Features.Notifications.Common.ExternalMessageDispatcher"/>):
/// this is a synchronous request/response flow the user is actively
/// waiting on, so it calls <see cref="IMessagingService"/> directly instead
/// of queuing for a background sweep to pick up later. Always SMS, not
/// WhatsApp, since WhatsApp requires the recipient to have first opted
/// into Twilio's sender (the sandbox join flow, or a real WhatsApp Business
/// number) - a brand-new, unverified number can't be assumed to have done
/// that yet.
/// </summary>
public class RequestPhoneVerificationCommandHandler
    : IRequestHandler<RequestPhoneVerificationCommand, RequestPhoneVerificationResult>
{
    // Cooldown between OTP sends - each send is a real cost (an SMS) and an
    // abuse vector (spamming someone else's phone), not just a UX nicety.
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IMessagingService _messagingService;
    private readonly ICurrentUserService _currentUser;

    public RequestPhoneVerificationCommandHandler(
        UserManager<ApplicationUser> userManager,
        IMessagingService messagingService,
        ICurrentUserService currentUser)
    {
        _userManager = userManager;
        _messagingService = messagingService;
        _currentUser = currentUser;
    }

    public async Task<RequestPhoneVerificationResult> Handle(
        RequestPhoneVerificationCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User", userId);

        var targetPhone = string.IsNullOrWhiteSpace(request.PhoneNumber)
            ? user.PhoneNumber
            : request.PhoneNumber.Trim();

        if (string.IsNullOrWhiteSpace(targetPhone))
        {
            throw new System.ComponentModel.DataAnnotations.ValidationException("لا يوجد رقم هاتف لتوثيقه - برجاء إدخال رقم أولًا.");
        }

        if (user.PhoneNumberConfirmed
            && string.Equals(user.PhoneNumber, targetPhone, StringComparison.Ordinal))
        {
            // Nothing to do - re-sending a code for an already-confirmed,
            // unchanged number would just be noise (and a needless SMS cost).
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
                "تعذر إرسال كود التحقق حاليًا. برجاء المحاولة لاحقًا أو التأكد من صحة رقم الهاتف.");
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
