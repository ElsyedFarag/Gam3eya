using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Application.Features.Auth.Commands;

public record RegisterCommand(
    string FirstName,
    string LastName,
    string Email,
    string PhoneNumber,
    string Password,
    bool AcceptTerms,
    string? IpAddress = null
) : IRequest<RegisterResult>;

/// <summary>
/// Deliberately carries no AccessToken/RefreshToken - registering an
/// account no longer starts a session (see LoginCommandHandler's
/// EmailConfirmed check). The caller must confirm their email via the
/// link sent to <see cref="Email"/> and then sign in normally through
/// POST /auth/login. <see cref="PhoneOtpSent"/> tells the frontend
/// whether the inline OTP step on the registration page has something to
/// verify yet, or whether it should offer an immediate resend instead
/// (see AuthController's register/resend-phone-otp).
/// </summary>
public record RegisterResult(
    Guid UserId,
    string FirstName,
    string LastName,
    string Email,
    string PhoneNumber,
    bool PhoneNumberConfirmed,
    bool EmailConfirmationRequired,
    bool PhoneOtpSent
);

public class RegisterCommandHandler
    : IRequestHandler<RegisterCommand, RegisterResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailService _emailService;
    private readonly IMessagingService _messagingService;
    private readonly ILogger<RegisterCommandHandler> _logger;

    public RegisterCommandHandler(
        UserManager<ApplicationUser> userManager,
        IEmailService emailService,
        IMessagingService messagingService,
        ILogger<RegisterCommandHandler> logger)
    {
        _userManager = userManager;
        _emailService = emailService;
        _messagingService = messagingService;
        _logger = logger;
    }

    public async Task<RegisterResult> Handle(
        RegisterCommand request,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var existingUser =
            await _userManager.FindByEmailAsync(normalizedEmail);

        if (existingUser is not null)
        {
            throw new ConflictException(
                "A user with this email already exists.");
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = normalizedEmail,
            UserName = normalizedEmail,
            PhoneNumber = request.PhoneNumber.Trim(),
            EmailConfirmed = false,
            // Validator already requires AcceptTerms == true before this
            // handler ever runs (registration is the one flow where
            // "haven't accepted yet" isn't a valid intermediate state -
            // unlike an existing account, which can legitimately exist
            // with AcceptedTermsAt == null until this feature's rollout
            // catches up to them, see GetTermsStatusQueryHandler).
            AcceptedTermsAt = DateTime.UtcNow,
            AcceptedTermsVersion = LegalDocuments.CurrentTermsVersion,
        };

        var createResult = await _userManager.CreateAsync(
            user,
            request.Password);

        if (!createResult.Succeeded)
        {
            var errors = createResult.Errors
                .GroupBy(x => x.Code)
                .ToDictionary(
                    x => x.Key,
                    x => x
                        .Select(e => e.Description)
                        .ToArray());

            throw new ValidationException(errors);
        }

        if (!await _userManager.IsInRoleAsync(user, Roles.User))
        {
            await _userManager.AddToRoleAsync(user, Roles.User);
        }

        var confirmationToken =
            await _userManager.GenerateEmailConfirmationTokenAsync(user);

        try
        {
            await _emailService.SendEmailConfirmationAsync(
                user.Email!,
                user.Id.ToString(),
                confirmationToken,
                cancellationToken);
        }
        catch (Exception ex)
        {
            // The account is already created and committed (CreateAsync
            // above succeeded) - an SMTP hiccup (wrong/expired app
            // password, Gmail rate limit, transient network issue) must
            // not turn a successful registration into a 500 the caller
            // interprets as "account was not created", when it in fact
            // was. EmailService already logged the full exception; this
            // is just enough to make "the confirmation email for this
            // registration never went out" independently discoverable
            // without re-dumping the same stack trace. The member can
            // still get a working link via POST
            // /auth/resend-email-confirmation once the mail server issue
            // is fixed.
            _logger.LogWarning(
                ex,
                "[Auth] Registration succeeded for UserId={UserId} but the confirmation email " +
                "could not be sent. They can retry via resend-email-confirmation once fixed.",
                user.Id);
        }

        // Kick the phone-verification OTP off immediately so the
        // registration page's inline "enter the code" step (see
        // VerifyRegistrationPhoneCommand) has something to verify right
        // away, instead of making the user hit a separate "send code"
        // button first. A delivery failure here isn't fatal to account
        // creation - PhoneOtpSent tells the frontend to fall back to its
        // resend action (POST /auth/register/resend-phone-otp) rather
        // than sitting on a code that never arrived.
        var phoneOtpSent = await TrySendPhoneOtpAsync(user, cancellationToken);

        return new RegisterResult(
            user.Id,
            user.FirstName,
            user.LastName,
            user.Email!,
            user.PhoneNumber!,
            user.PhoneNumberConfirmed,
            EmailConfirmationRequired: !user.EmailConfirmed,
            PhoneOtpSent: phoneOtpSent);
    }

    private async Task<bool> TrySendPhoneOtpAsync(
        ApplicationUser user,
        CancellationToken cancellationToken)
    {
        var otp = await _userManager.GenerateChangePhoneNumberTokenAsync(
            user,
            user.PhoneNumber!);

        var sendResult = await _messagingService.SendSmsAsync(
            user.PhoneNumber!,
            $"كود التحقق الخاص بك في Gam3eya هو: {otp}. صالح لدقائق قليلة فقط - لا تشاركه مع أحد.",
            cancellationToken);

        if (!sendResult.Success)
        {
            return false;
        }

        user.PhoneVerificationLastSentAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);

        return true;
    }
}
