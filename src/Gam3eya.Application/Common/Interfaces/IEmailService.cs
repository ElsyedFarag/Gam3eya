namespace Gam3eya.Application.Common.Interfaces;

public interface IEmailService
{
    Task SendEmailConfirmationAsync(
        string toEmail,
        string userId,
        string confirmationToken,
        CancellationToken cancellationToken = default);

    Task SendPasswordResetAsync(
        string toEmail,
        string userId,
        string resetToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Welcome email for a back-office account created by the SuperAdmin. Carries a
    /// one-time "choose your password" link (the normal password-reset token), so the
    /// SuperAdmin never sees or types the new person's password.
    /// </summary>
    Task SendStaffInvitationAsync(
        string toEmail,
        string firstName,
        string userId,
        string passwordSetupToken,
        IReadOnlyList<string> roleLabels,
        CancellationToken cancellationToken = default);

    Task SendGroupInvitationAsync(
        string toEmail,
        string inviteeFirstName,
        string groupName,
        string invitationToken,
        CancellationToken cancellationToken = default);
}
