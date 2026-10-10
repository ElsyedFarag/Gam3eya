using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Application.Features.Auth.Commands;

public record ForgotPasswordCommand(string Email) : IRequest<ForgotPasswordResult>;

public record ForgotPasswordResult(bool Success);

public class ForgotPasswordCommandHandler
    : IRequestHandler<ForgotPasswordCommand, ForgotPasswordResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailService _emailService;
    private readonly ILogger<ForgotPasswordCommandHandler> _logger;

    public ForgotPasswordCommandHandler(
        UserManager<ApplicationUser> userManager,
        IEmailService emailService,
        ILogger<ForgotPasswordCommandHandler> logger)
    {
        _userManager = userManager;
        _emailService = emailService;
        _logger = logger;
    }

    public async Task<ForgotPasswordResult> Handle(
        ForgotPasswordCommand request,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var user = await _userManager.FindByEmailAsync(normalizedEmail);

        // Always report success, whether or not the account exists or is
        // active, so this endpoint can't be used to enumerate registered
        // email addresses.
        if (user is null || !user.IsActive)
        {
            return new ForgotPasswordResult(true);
        }

        var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);

        try
        {
            await _emailService.SendPasswordResetAsync(
                user.Email!,
                user.Id.ToString(),
                resetToken,
                cancellationToken);
        }
        catch (Exception ex)
        {
            // Still return success below even on failure - anything else
            // would turn "the mail server happened to be down" into a way
            // to tell a real account from a nonexistent one (a working
            // account gets a different response than a made-up email
            // would), exactly the enumeration oracle the comment above
            // this method exists to prevent. EmailService already logged
            // the full exception.
            _logger.LogWarning(
                ex,
                "[Auth] Password reset email could not be sent for UserId={UserId}. " +
                "Still reporting success to the caller (see this method's doc comment).",
                user.Id);
        }

        return new ForgotPasswordResult(true);
    }
}
