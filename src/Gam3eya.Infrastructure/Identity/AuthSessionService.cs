using Gam3eya.Application.Common.Helpers;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Auth.Commands;
using Gam3eya.Application.Features.Auth.Common;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Infrastructure.Identity;

public class AuthSessionService : IAuthSessionService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtService _jwtService;
    private readonly IRefreshTokenService _refreshTokenService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<AuthSessionService> _logger;

    public AuthSessionService(
        UserManager<ApplicationUser> userManager,
        IJwtService jwtService,
        IRefreshTokenService refreshTokenService,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        ILogger<AuthSessionService> logger)
    {
        _userManager = userManager;
        _jwtService = jwtService;
        _refreshTokenService = refreshTokenService;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<LoginResult> IssueSessionAsync(
        ApplicationUser user,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var roles = await _userManager.GetRolesAsync(user);

        user.LastLoginAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);

        var accessToken = _jwtService.GenerateAccessToken(user, roles);

        // Must be evaluated BEFORE the new token is stored, otherwise the
        // brand-new session would count as the device's own history.
        var deviceLabel = UserAgentDescriber.Describe(_currentUser.UserAgent);
        var isNewDevice = await _refreshTokenService.IsNewDeviceAsync(
            user.Id, deviceLabel, cancellationToken);

        var refreshToken = await _refreshTokenService.GenerateAsync(
            user.Id,
            ipAddress,
            cancellationToken);

        if (isNewDevice)
        {
            await NotifyNewDeviceAsync(user.Id, deviceLabel, ipAddress, cancellationToken);
        }

        return new LoginResult(
            RequiresTwoFactor: false,
            UserId: user.Id,
            FirstName: user.FirstName,
            LastName: user.LastName,
            Email: user.Email!,
            PhoneNumber: user.PhoneNumber!,
            PhoneNumberConfirmed: user.PhoneNumberConfirmed,
            Roles: roles.ToList(),
            AccessToken: accessToken,
            RefreshToken: refreshToken.RawToken!,
            RefreshTokenExpiresAt: refreshToken.ExpiresAt,
            // Ordinal comparison on purpose: this is a version tag, not
            // user-facing text, so no culture-specific casing/normalization
            // rules should apply to it.
            RequiresTermsAcceptance: !string.Equals(
                user.AcceptedTermsVersion,
                LegalDocuments.CurrentTermsVersion,
                StringComparison.Ordinal));
    }

    /// <summary>
    /// In-app notification + audit entry for a sign-in from a device type the
    /// account hasn't used before. Strictly best-effort: the user has already
    /// passed every credential check, so a failure to record the alert must
    /// never turn into a failed login. Granularity is the device label
    /// ("Chrome على Windows"), not the IP - mobile IPs change constantly and
    /// an alert on every one would train users to ignore it.
    /// </summary>
    private async Task NotifyNewDeviceAsync(
        Guid userId,
        string deviceLabel,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        try
        {
            var where = string.IsNullOrWhiteSpace(ipAddress) ? string.Empty : $" (IP: {ipAddress})";

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                userId,
                "تسجيل دخول من جهاز جديد",
                $"تم تسجيل الدخول لحسابك من {deviceLabel}{where}. لو مش إنت، سجّل خروج الجهاز ده من الأمان وغيّر كلمة المرور فورًا.",
                NotificationType.System,
                cancellationToken);

            await AuthAuditLogger.LogAsync(
                _unitOfWork, _currentUser,
                action: "NewDeviceLogin",
                userId: userId,
                newValues: new { DeviceLabel = deviceLabel, IpAddress = ipAddress },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[Auth] Failed to record the new-device alert for UserId={UserId}", userId);
        }
    }
}
