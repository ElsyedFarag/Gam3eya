using System.Security.Claims;
using Gam3eya.API.Common;
using Gam3eya.Application.Features.Auth.Commands;
using Gam3eya.Application.Features.Auth.Dtos;
using Gam3eya.Application.Features.Auth.Queries;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Gam3eya.API.Controllers;

[Route("api/[controller]")]
[EnableRateLimiting(RateLimiting.AuthPolicy)]
public class AuthController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public AuthController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Registers a new user account and sends an email confirmation link.
    /// </summary>
    [HttpPost("register")]
    [ProducesResponseType(typeof(ApiResponse<RegisterResult>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(
        [FromBody] RegisterDto request,
        CancellationToken cancellationToken)
    {
        var command = new RegisterCommand(
            request.FirstName,
            request.LastName,
            request.Email,
            request.PhoneNumber,
            request.Password,
            request.AcceptTerms,
            GetClientIpAddress());

        var result = await _mediator.Send(command, cancellationToken);

        return CreatedResponse(
            result,
            "User registered successfully. Please check your email to confirm your account.");
    }

    /// <summary>
    /// Confirms the phone OTP sent at registration, as the inline second
    /// step on the registration page itself. Unauthenticated - registering
    /// no longer issues a session, so the caller is identified by the
    /// <c>userId</c> from the register response instead of a bearer token.
    /// </summary>
    [HttpPost("register/verify-phone")]
    [ProducesResponseType(typeof(ApiResponse<VerifyPhoneNumberResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> VerifyRegistrationPhone(
        [FromBody] VerifyRegistrationPhoneDto request,
        CancellationToken cancellationToken)
    {
        var command = new VerifyRegistrationPhoneCommand(
            request.UserId,
            request.PhoneNumber,
            request.Code);

        var result = await _mediator.Send(command, cancellationToken);

        return Success(result, "تم توثيق رقم الهاتف بنجاح.");
    }

    /// <summary>
    /// Re-sends the OTP for <see cref="VerifyRegistrationPhone"/>, e.g. if
    /// the original SMS at registration failed or its code expired.
    /// Rate-limited both by AuthPolicy and a 60-second per-user resend
    /// cooldown enforced in the handler.
    /// </summary>
    [HttpPost("register/resend-phone-otp")]
    [ProducesResponseType(typeof(ApiResponse<RequestPhoneVerificationResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ResendRegistrationPhoneOtp(
        [FromBody] ResendRegistrationPhoneOtpDto request,
        CancellationToken cancellationToken)
    {
        var command = new ResendRegistrationPhoneOtpCommand(request.UserId);

        var result = await _mediator.Send(command, cancellationToken);

        return Success(result, "تم إرسال كود التحقق عبر رسالة نصية.");
    }

    /// <summary>
    /// Authenticates a user with email and password and issues an access/refresh token pair.
    /// </summary>
    [HttpPost("login")]
    [ProducesResponseType(typeof(ApiResponse<LoginResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Login(
        [FromBody] LoginDto request,
        CancellationToken cancellationToken)
    {
        var command = new LoginCommand(
            request.Email,
            request.Password,
            GetClientIpAddress());

        var result = await _mediator.Send(command, cancellationToken);

        return Success(result, "Logged in successfully.");
    }

    /// <summary>
    /// Exchanges an expired access token and a valid, active refresh token for a new token pair.
    /// The refresh token used in the request is revoked and replaced (rotation).
    /// </summary>
    [HttpPost("refresh-token")]
    [ProducesResponseType(typeof(ApiResponse<RefreshTokenResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshToken(
        [FromBody] RefreshTokenRequestDto request,
        CancellationToken cancellationToken)
    {
        var command = new RefreshTokenCommand(
            request.AccessToken,
            request.RefreshToken,
            GetClientIpAddress());

        var result = await _mediator.Send(command, cancellationToken);

        return Success(result, "Token refreshed successfully.");
    }

    /// <summary>
    /// Revokes the supplied refresh token, ending the current session. Requires a valid access token.
    /// </summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Logout(
        [FromBody] LogoutDto request,
        CancellationToken cancellationToken)
    {
        var command = new LogoutCommand(
            request.RefreshToken,
            GetCurrentUserId(),
            GetClientIpAddress());

        await _mediator.Send(command, cancellationToken);

        return Success(message: "Logged out successfully.");
    }

    /// <summary>
    /// Sends a password reset email if an active account exists for the given address.
    /// Always returns success to avoid revealing whether an email is registered.
    /// </summary>
    [HttpPost("forgot-password")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordDto request,
        CancellationToken cancellationToken)
    {
        var command = new ForgotPasswordCommand(request.Email);

        await _mediator.Send(command, cancellationToken);

        return Success(message: "If an account with this email exists, a password reset link has been sent.");
    }

    /// <summary>
    /// Resets a user's password using the token issued via the forgot-password flow.
    /// All of the user's existing sessions are revoked afterwards.
    /// </summary>
    [HttpPost("reset-password")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordDto request,
        CancellationToken cancellationToken)
    {
        var command = new ResetPasswordCommand(
            request.UserId,
            request.Token,
            request.NewPassword,
            request.ConfirmPassword);

        await _mediator.Send(command, cancellationToken);

        return Success(message:"Password has been reset successfully. Please log in with your new password.");
    }

    /// <summary>
    /// Confirms a user's email address using the token issued at registration.
    /// </summary>
    [HttpPost("confirm-email")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ConfirmEmail(
        [FromBody] ConfirmEmailDto request,
        CancellationToken cancellationToken)
    {
        var command = new ConfirmEmailCommand(request.UserId, request.Token);

        await _mediator.Send(command, cancellationToken);

        return Success(message: "Email confirmed successfully.");
    }

    /// <summary>
    /// Re-sends the account-confirmation email, for someone who lost the
    /// original one or let its link expire - the only way back in, since
    /// <see cref="Login"/> refuses to sign in an unconfirmed account.
    /// Always returns success to avoid revealing whether an email is
    /// registered, same as <see cref="ForgotPassword"/>.
    /// </summary>
    [HttpPost("resend-email-confirmation")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ResendEmailConfirmation(
        [FromBody] ResendEmailConfirmationDto request,
        CancellationToken cancellationToken)
    {
        var command = new ResendEmailConfirmationCommand(request.Email);

        await _mediator.Send(command, cancellationToken);

        return Success(message: "إذا كان هذا البريد الإلكتروني مسجلاً ولم يتم تأكيده بعد، فسيصلك رابط تفعيل جديد.");
    }

    /// <summary>
    /// Sends a 6-digit SMS OTP to verify (or change to) a phone number.
    /// Rate-limited both by AuthPolicy (controller-wide) and a 60-second
    /// per-user resend cooldown enforced in the handler.
    /// </summary>
    [HttpPost("phone/request-otp")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<RequestPhoneVerificationResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RequestPhoneVerification(
        [FromBody] RequestPhoneVerificationDto request,
        CancellationToken cancellationToken)
    {
        var command = new RequestPhoneVerificationCommand(request.PhoneNumber);

        var result = await _mediator.Send(command, cancellationToken);

        return Success(result, "تم إرسال كود التحقق عبر رسالة نصية.");
    }

    /// <summary>
    /// Confirms the OTP sent via <see cref="RequestPhoneVerification"/>.
    /// On success, marks the phone number confirmed - this is what makes
    /// WhatsApp/SMS notifications actually start being delivered for this
    /// user (see ExternalMessageDispatcher).
    /// </summary>
    [HttpPost("phone/verify-otp")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<VerifyPhoneNumberResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyPhoneNumber(
        [FromBody] VerifyPhoneNumberDto request,
        CancellationToken cancellationToken)
    {
        var command = new VerifyPhoneNumberCommand(request.PhoneNumber, request.Code);

        var result = await _mediator.Send(command, cancellationToken);

        return Success(result, "تم توثيق رقم الهاتف بنجاح.");
    }

    /// <summary>
    /// Completes a login for an account with 2FA enabled: exchanges the
    /// short-lived challenge token from <see cref="Login"/> plus the SMS
    /// code for a real access/refresh token pair.
    /// </summary>
    [HttpPost("2fa/verify")]
    [ProducesResponseType(typeof(ApiResponse<LoginResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> VerifyLoginTwoFactor(
        [FromBody] VerifyLoginTwoFactorDto request,
        CancellationToken cancellationToken)
    {
        var command = new VerifyLoginTwoFactorCommand(
            request.ChallengeToken,
            request.Code,
            GetClientIpAddress());

        var result = await _mediator.Send(command, cancellationToken);

        return Success(result, "Logged in successfully.");
    }

    /// <summary>
    /// Resends the login-time OTP for an in-progress 2FA challenge.
    /// Rate-limited both by AuthPolicy and a 60-second per-user resend cooldown.
    /// </summary>
    [HttpPost("2fa/resend")]
    [ProducesResponseType(typeof(ApiResponse<RequestPhoneVerificationResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ResendLoginTwoFactor(
        [FromBody] ResendLoginTwoFactorDto request,
        CancellationToken cancellationToken)
    {
        var command = new ResendLoginTwoFactorCommand(request.ChallengeToken);

        var result = await _mediator.Send(command, cancellationToken);

        return Success(result, "تم إعادة إرسال كود التحقق.");
    }

    /// <summary>
    /// Returns the calling user's current 2FA status, for a Settings screen.
    /// </summary>
    [HttpGet("2fa/status")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<TwoFactorStatusDetailsResult>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTwoFactorStatus(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetTwoFactorStatusQuery(), cancellationToken);

        return Success(result);
    }

    /// <summary>
    /// Step 1 of turning 2FA on: sends an OTP to the account's confirmed
    /// phone number. Requires <see cref="ConfirmEnableTwoFactor"/> to
    /// actually take effect.
    /// </summary>
    [HttpPost("2fa/enable")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<RequestPhoneVerificationResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> EnableTwoFactor(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new EnableTwoFactorCommand(), cancellationToken);

        return Success(result, "تم إرسال كود تفعيل المصادقة الثنائية.");
    }

    /// <summary>
    /// Step 2 of turning 2FA on: confirms the OTP sent by <see cref="EnableTwoFactor"/>.
    /// </summary>
    [HttpPost("2fa/enable/confirm")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<TwoFactorStatusResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ConfirmEnableTwoFactor(
        [FromBody] ConfirmEnableTwoFactorDto request,
        CancellationToken cancellationToken)
    {
        var command = new ConfirmEnableTwoFactorCommand(request.Code);

        var result = await _mediator.Send(command, cancellationToken);

        return Success(result, "تم تفعيل المصادقة الثنائية بنجاح.");
    }

    /// <summary>
    /// Turns 2FA off. Requires the current password, since this is a
    /// security downgrade on the account.
    /// </summary>
    [HttpPost("2fa/disable")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<TwoFactorStatusResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DisableTwoFactor(
        [FromBody] DisableTwoFactorDto request,
        CancellationToken cancellationToken)
    {
        var command = new DisableTwoFactorCommand(request.Password);

        var result = await _mediator.Send(command, cancellationToken);

        return Success(result, "تم إيقاف المصادقة الثنائية.");
    }

    /// <summary>
    /// Changes the password for the calling (already authenticated) user.
    /// Requires the current password, unlike <see cref="ForgotPassword"/> +
    /// <see cref="ResetPassword"/> which is for someone who's lost access
    /// entirely. All of the user's existing sessions are revoked afterwards,
    /// the same as a reset - the caller stays logged in on this device
    /// until their current access token naturally expires, but every
    /// refresh token (including this device's) is invalidated.
    /// </summary>
    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordDto request,
        CancellationToken cancellationToken)
    {
        var command = new ChangePasswordCommand(
            request.CurrentPassword,
            request.NewPassword,
            request.ConfirmPassword,
            GetClientIpAddress());

        await _mediator.Send(command, cancellationToken);

        return Success(message: "تم تغيير كلمة المرور بنجاح. برجاء تسجيل الدخول مرة أخرى.");
    }

    /// <summary>
    /// Whether the signed-in user still needs to accept the current
    /// Terms of Service / Privacy Policy - see
    /// Gam3eya.Contracts.Constants.LegalDocuments.CurrentTermsVersion and
    /// GetTermsStatusQueryHandler. Meant to be checked once on app boot
    /// (a stored token can be older than the last Terms bump), separate
    /// from the RequiresTermsAcceptance flag already returned by
    /// /auth/login and /auth/2fa/verify at the moment of signing in.
    /// </summary>
    [HttpGet("terms-status")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<TermsStatusResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTermsStatus(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetTermsStatusQuery(), cancellationToken);
        return Success(result);
    }

    /// <summary>
    /// Records that the signed-in user accepts the current Terms of
    /// Service / Privacy Policy version. For brand-new accounts,
    /// acceptance is mandatory at registration instead (see
    /// RegisterCommandHandler) - this endpoint is for an existing session
    /// catching up after RequiresTermsAcceptance/terms-status says it
    /// needs to.
    /// </summary>
    [HttpPost("accept-terms")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<AcceptTermsResult>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AcceptTerms(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new AcceptTermsCommand(), cancellationToken);
        return Success(result, "تم تسجيل موافقتك على الشروط والأحكام.");
    }

    /// <summary>Starts switching 2FA to an authenticator app: returns the secret and otpauth:// URI.</summary>
    [HttpPost("2fa/authenticator/setup")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<SetupAuthenticatorResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> SetupAuthenticator(
        [FromBody] SetupAuthenticatorDto request,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(
            new SetupAuthenticatorCommand(request.Password), cancellationToken);

        return Success(result, "امسح الكود بتطبيق المصادقة ثم أدخل الكود للتأكيد.");
    }

    /// <summary>Confirms the first code from the app, enables it, and returns the one-time recovery codes.</summary>
    [HttpPost("2fa/authenticator/confirm")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<RecoveryCodesResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ConfirmAuthenticator(
        [FromBody] ConfirmAuthenticatorDto request,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(
            new ConfirmAuthenticatorCommand(request.Code), cancellationToken);

        return Success(result, "تم تفعيل تطبيق المصادقة. احفظ أكواد الاسترداد في مكان آمن.");
    }

    /// <summary>Replaces all recovery codes with a new set (old ones stop working).</summary>
    [HttpPost("2fa/recovery-codes/regenerate")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<RecoveryCodesResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RegenerateRecoveryCodes(
        [FromBody] RegenerateRecoveryCodesDto request,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(
            new RegenerateRecoveryCodesCommand(request.Password), cancellationToken);

        return Success(result, "تم إنشاء أكواد استرداد جديدة.");
    }

    /// <summary>
    /// Lists the devices currently signed in to the caller's account. The
    /// client may send its own refresh token in the <c>X-Refresh-Token</c>
    /// header so the response can flag which row is "this device".
    /// </summary>
    [HttpGet("sessions")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<SessionDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSessions(CancellationToken cancellationToken)
    {
        var currentRefreshToken = Request.Headers["X-Refresh-Token"].ToString();

        var result = await _mediator.Send(
            new GetMySessionsQuery(string.IsNullOrWhiteSpace(currentRefreshToken) ? null : currentRefreshToken),
            cancellationToken);

        return Success(result, "Sessions retrieved successfully.");
    }

    /// <summary>Signs out a single device. Its access token stops working at its natural expiry.</summary>
    [HttpDelete("sessions/{sessionId:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevokeSession(
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        await _mediator.Send(
            new RevokeSessionCommand(sessionId, GetClientIpAddress()),
            cancellationToken);

        return Success(message: "تم تسجيل الخروج من الجهاز.");
    }

    /// <summary>Signs out every device except the caller's own.</summary>
    [HttpPost("sessions/revoke-others")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<RevokeOtherSessionsResult>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RevokeOtherSessions(
        [FromBody] LogoutDto request,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(
            new RevokeOtherSessionsCommand(request.RefreshToken, GetClientIpAddress()),
            cancellationToken);

        return Success(result, "تم تسجيل الخروج من باقي الأجهزة.");
    }

    /// <summary>
    /// Reads the client IP from HttpContext.Connection.RemoteIpAddress
    /// only - never re-parses X-Forwarded-For (or any other forwarded
    /// header) directly here. By the time a request reaches this
    /// controller, Program.cs's ForwardedHeadersMiddleware has already
    /// decided what RemoteIpAddress should be: the real client IP if this
    /// request came through a proxy listed in
    /// ReverseProxy:TrustedProxies/TrustedNetworks, or the raw TCP peer
    /// address otherwise. Re-reading X-Forwarded-For by hand here (as
    /// this method used to) throws that trust decision away completely -
    /// literally anyone, proxy or not, can set that header to any value
    /// they like, which would let a caller freely spoof the IP address
    /// this API logs into every AuditLog row (RegisterCommandHandler,
    /// AuthAuditLogger, ...) and hands to the per-IP auth rate limiter to
    /// partition on, defeating both.
    /// </summary>
    private string? GetClientIpAddress()
    {
        return HttpContext.Connection.RemoteIpAddress?.ToString();
    }

    private Guid? GetCurrentUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
