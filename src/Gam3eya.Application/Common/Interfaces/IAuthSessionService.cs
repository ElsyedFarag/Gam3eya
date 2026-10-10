using Gam3eya.Application.Features.Auth.Commands;
using Gam3eya.Domain.Entities;

namespace Gam3eya.Application.Common.Interfaces;

/// <summary>
/// Issues the final access/refresh token pair for a user who has already
/// been fully authenticated (password check, plus OTP verification if 2FA
/// is on). Pulled out of <c>LoginCommandHandler</c> so that both a direct
/// login and <c>VerifyLoginTwoFactorCommandHandler</c> can reach it without
/// one MediatR handler depending on another concrete handler.
/// </summary>
public interface IAuthSessionService
{
    Task<LoginResult> IssueSessionAsync(
        ApplicationUser user,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
