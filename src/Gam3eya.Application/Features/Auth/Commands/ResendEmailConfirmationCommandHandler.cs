using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Application.Features.Auth.Commands;

/// <summary>
/// Re-sends the account-confirmation email for someone who lost the
/// original one from RegisterCommandHandler (or let its link expire) -
/// this is the only way back in now that LoginCommandHandler refuses to
/// sign in an account with an unconfirmed email. Mirrors
/// ForgotPasswordCommand's shape deliberately: same "always report
/// success" behavior so this can't be used to enumerate registered email
/// addresses either.
/// </summary>
public record ResendEmailConfirmationCommand(string Email) : IRequest<ResendEmailConfirmationResult>;

public record ResendEmailConfirmationResult(bool Success);

public class ResendEmailConfirmationCommandHandler
    : IRequestHandler<ResendEmailConfirmationCommand, ResendEmailConfirmationResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailService _emailService;
    private readonly ILogger<ResendEmailConfirmationCommandHandler> _logger;

    public ResendEmailConfirmationCommandHandler(
        UserManager<ApplicationUser> userManager,
        IEmailService emailService,
        ILogger<ResendEmailConfirmationCommandHandler> logger)
    {
        _userManager = userManager;
        _emailService = emailService;
        _logger = logger;
    }

    public async Task<ResendEmailConfirmationResult> Handle(
        ResendEmailConfirmationCommand request,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var user = await _userManager.FindByEmailAsync(normalizedEmail);

        // Always report success, whether or not the account exists, is
        // active, or is already confirmed, so this endpoint can't be used
        // to enumerate registered email addresses (same reasoning as
        // ForgotPasswordCommandHandler).
        if (user is null || !user.IsActive || user.EmailConfirmed)
        {
            return new ResendEmailConfirmationResult(true);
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
            // Still return success below - a mail-server outage must not
            // become a way to tell a real, unconfirmed account apart from
            // a made-up email address (the exact enumeration oracle this
            // method's "always report success" design exists to close).
            // EmailService already logged the full exception.
            _logger.LogWarning(
                ex,
                "[Auth] Resend-confirmation email could not be sent for UserId={UserId}. " +
                "Still reporting success to the caller (see this method's doc comment).",
                user.Id);
        }

        return new ResendEmailConfirmationResult(true);
    }
}
