using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Helpers;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Application.Features.Auth.Commands;

/// <param name="Email">
/// An email address OR a phone number - despite the name (kept as-is so
/// the wire format/JSON field name "email" doesn't change for existing
/// clients), see LoginCommandHandler.ResolveUserAsync for how this is
/// told apart and looked up.
/// </param>
public record LoginCommand(
    string Email,
    string Password,
    string? IpAddress = null
) : IRequest<LoginResult>;

/// <summary>
/// When <see cref="RequiresTwoFactor"/> is <c>true</c>, the password check
/// alone has succeeded but no session has been created yet: only
/// <see cref="ChallengeToken"/> and <see cref="MaskedPhoneNumber"/> are
/// populated, and the caller must complete <c>POST /auth/2fa/verify</c>
/// before getting real tokens. Otherwise this is a normal, immediate login
/// result and every field except those two is populated.
/// </summary>
public record LoginResult(
    bool RequiresTwoFactor,
    string? ChallengeToken = null,
    string? MaskedPhoneNumber = null,
    Guid? UserId = null,
    string? FirstName = null,
    string? LastName = null,
    string? Email = null,
    string? PhoneNumber = null,
    bool? PhoneNumberConfirmed = null,
    IReadOnlyCollection<string>? Roles = null,
    string? AccessToken = null,
    string? RefreshToken = null,
    DateTime? RefreshTokenExpiresAt = null,
    /// <summary>
    /// True when this user has never accepted the current
    /// Gam3eya.Contracts.Constants.LegalDocuments.CurrentTermsVersion -
    /// either they registered before this feature existed, or the Terms
    /// were updated since they last accepted. Always false while
    /// RequiresTwoFactor is true (no session/user context to check yet -
    /// see AuthSessionService.IssueSessionAsync, the one place this is
    /// actually computed). The frontend should block further use behind
    /// a Terms-acceptance prompt (POST /auth/accept-terms) when this is
    /// true, rather than treating it as a login failure.
    /// </summary>
    bool RequiresTermsAcceptance = false,
    /// <summary>
    /// Only set while RequiresTwoFactor is true: "Sms" or "Authenticator".
    /// Tells the client which prompt to show (and whether "resend code"
    /// makes sense).
    /// </summary>
    string? TwoFactorMethod = null
);

public class LoginCommandHandler : IRequestHandler<LoginCommand, LoginResult>
{
    // Same cooldown/reasoning as RequestPhoneVerificationCommandHandler -
    // each send is a real SMS cost and an abuse vector.
    private static readonly TimeSpan TwoFactorResendCooldown = TimeSpan.FromSeconds(60);

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IJwtService _jwtService;
    private readonly IAuthSessionService _authSessionService;
    private readonly IMessagingService _messagingService;
    private readonly ILogger<LoginCommandHandler> _logger;

    public LoginCommandHandler(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IJwtService jwtService,
        IAuthSessionService authSessionService,
        IMessagingService messagingService,
        ILogger<LoginCommandHandler> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _jwtService = jwtService;
        _authSessionService = authSessionService;
        _messagingService = messagingService;
        _logger = logger;
    }

    public async Task<LoginResult> Handle(
        LoginCommand request,
        CancellationToken cancellationToken)
    {
        var user = await ResolveUserAsync(request.Email, cancellationToken);

        if (user is null)
        {
            throw new UnauthorizedAccessException(
                "Invalid email or password.");
        }

        if (!user.IsActive)
        {
            throw new ForbiddenException(
                "This account has been suspended. Please contact support.");
        }

        // Registration no longer starts a session by itself (see
        // RegisterCommandHandler) precisely so this check is reachable:
        // an account with an unconfirmed email must not be able to sign
        // in at all, not just show a banner after the fact.
        if (!user.EmailConfirmed)
        {
            throw new ForbiddenException(
                "برجاء تأكيد بريدك الإلكتروني أولاً. تحقق من صندوق الوارد الخاص بك.");
        }

        var signInResult = await _signInManager.CheckPasswordSignInAsync(
            user,
            request.Password,
            lockoutOnFailure: true);

        if (signInResult.IsLockedOut)
        {
            throw new ForbiddenException(
                "This account is temporarily locked due to multiple failed login attempts. Please try again later.");
        }

        if (!signInResult.Succeeded)
        {
            throw new UnauthorizedAccessException(
                "Invalid email or password.");
        }

        // Password is correct at this point. If 2FA is on, stop here: send
        // the OTP and hand back a short-lived challenge token instead of
        // real access/refresh tokens - those are only issued once
        // VerifyLoginTwoFactorCommand confirms the code.
        if (user.TwoFactorEnabled)
        {
            return await BeginTwoFactorChallengeAsync(user, cancellationToken);
        }

        return await _authSessionService.IssueSessionAsync(user, request.IpAddress, cancellationToken);
    }

    private async Task<LoginResult> BeginTwoFactorChallengeAsync(
        ApplicationUser user,
        CancellationToken cancellationToken)
    {
        if (user.AuthenticatorEnabled)
        {
            // Authenticator-app users read the code off their own device -
            // no SMS to send (or pay for), just hand back the challenge.
            return new LoginResult(
                RequiresTwoFactor: true,
                ChallengeToken: _jwtService.GenerateTwoFactorChallengeToken(user.Id),
                TwoFactorMethod: "Authenticator");
        }

        var now = DateTime.UtcNow;
        if (user.TwoFactorCodeLastSentAt is { } lastSentAt
            && now - lastSentAt < TwoFactorResendCooldown)
        {
            // A code from a few seconds ago is still valid and on its way -
            // just re-issue a challenge token pointing at it rather than
            // sending a second SMS.
        }
        else
        {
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
        }

        var challengeToken = _jwtService.GenerateTwoFactorChallengeToken(user.Id);

        return new LoginResult(
            RequiresTwoFactor: true,
            ChallengeToken: challengeToken,
            MaskedPhoneNumber: PhoneMasking.Mask(user.PhoneNumber!),
            TwoFactorMethod: "Sms");
    }

    /// <summary>
    /// Looks the account up by email or by phone number, whichever
    /// <paramref name="identifier"/> looks like - see
    /// LoginCommandValidator for the same "does this look like a phone
    /// number" check applied before this ever runs, and the frontend's
    /// LoginPage (looksLikePhoneNumber) for the identical live-as-you-type
    /// check that decides what the input field itself looks like.
    /// </summary>
    private async Task<ApplicationUser?> ResolveUserAsync(
        string identifier,
        CancellationToken cancellationToken)
    {
        var normalizedPhone = EgyptianMobileNumber.Normalize(identifier);

        if (normalizedPhone is null)
        {
            // Not an Egyptian mobile number. The login screen's phone input
            // lets people pick any country and sends a full international
            // number ("+9665..."), which registration stores verbatim - so
            // an international-looking identifier (no "@") is matched
            // against the stored PhoneNumber exactly, instead of being
            // mistaken for an email and silently failing.
            var trimmed = identifier.Trim();
            if (!trimmed.Contains('@')
                && System.Text.RegularExpressions.Regex.IsMatch(trimmed, @"^\+[0-9]{7,15}$"))
            {
                var internationalMatches = await _userManager.Users
                    .Where(u => u.PhoneNumber == trimmed)
                    .Take(2)
                    .ToListAsync(cancellationToken);

                // Same rule as below: PhoneNumber isn't unique yet, so an
                // ambiguous match is refused rather than guessed.
                return internationalMatches.Count == 1 ? internationalMatches[0] : null;
            }

            return await _userManager.FindByEmailAsync(
                trimmed.ToLowerInvariant());
        }

        // PhoneNumber's own validator (RegisterCommandValidator) only
        // requires "digits, optional leading +" - not this app's
        // Egyptian-specific normalized 01xxxxxxxxx shape - so someone who
        // registered with e.g. "+201012345678" typed verbatim would be
        // missed by an exact match against only the canonical form.
        // Trying every shape a legitimately-registered number might
        // actually be stored as costs nothing extra (still one indexed
        // query) and is far safer than silently failing their login.
        var significantDigits = normalizedPhone[1..]; // "1012345678", drops the leading 0
        var candidates = new[]
        {
            normalizedPhone,
            "+20" + significantDigits,
            "0020" + significantDigits,
            "20" + significantDigits,
        };

        var matches = await _userManager.Users
            .Where(u => u.PhoneNumber != null && candidates.Contains(u.PhoneNumber))
            .ToListAsync(cancellationToken);

        if (matches.Count > 1)
        {
            // PhoneNumber has no uniqueness constraint today (a known,
            // documented gap - see AUDIT.md/CHANGELOG's "تفرّد رقم
            // الهاتف" note). Picking one of several accounts that happen
            // to share a number would silently log the wrong person in,
            // which is worse than refusing outright - this becomes the
            // same "Invalid email or password" the caller already gets
            // for "no such account".
            _logger.LogWarning(
                "[Auth] Phone-based login matched {MatchCount} different accounts for the same " +
                "phone number - refusing to guess which one and treating this as a failed login. " +
                "PhoneNumber uniqueness is not actually enforced yet; see AUDIT.md.",
                matches.Count);

            return null;
        }

        return matches.Count == 1 ? matches[0] : null;
    }
}
