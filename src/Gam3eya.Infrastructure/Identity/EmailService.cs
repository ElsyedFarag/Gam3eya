using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Options;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Gam3eya.Infrastructure.Identity;

public class EmailService : IEmailService
{
    private readonly EmailSettings _emailSettings;
    private readonly FrontendSettings _frontendSettings;
    private readonly ILogger<EmailService> _logger;

    public EmailService(
        ILogger<EmailService> logger,
        IOptions<EmailSettings> options,
        IOptions<FrontendSettings> frontendOptions)
    {
        _logger = logger;
        _emailSettings = options.Value;
        _frontendSettings = frontendOptions.Value;
    }

    /// <summary>
    /// Builds an absolute, correctly-encoded link back to a page on the
    /// frontend SPA, e.g. "https://app.example.com/reset-password?userId=..&amp;token=..".
    /// The userId and token are always query-encoded: Identity's default
    /// tokens are plain base64 and can contain '+', '/', '=', all of which
    /// are meaningful characters in a query string.
    /// </summary>
    private string? TryBuildFrontendLink(
        string path,
        string userId,
        string token)
    {
        if (string.IsNullOrWhiteSpace(_frontendSettings.BaseUrl) ||
            _frontendSettings.BaseUrl.Contains("REPLACE_WITH", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "FrontendSettings:BaseUrl is not configured; sending a link-less email " +
                "with the raw token instead. Set FrontendSettings:BaseUrl so recipients " +
                "get a clickable link.");

            return null;
        }

        var baseUrl = _frontendSettings.BaseUrl.TrimEnd('/');

        return $"{baseUrl}/{path}" +
               $"?userId={Uri.EscapeDataString(userId)}" +
               $"&token={Uri.EscapeDataString(token)}";
    }

    public async Task SendEmailConfirmationAsync(
        string toEmail,
        string userId,
        string confirmationToken,
        CancellationToken cancellationToken = default)
    {
        var subject = "Confirm your Gam3eya account";

        var confirmationLink = TryBuildFrontendLink("confirm-email", userId, confirmationToken);

        var actionSection = confirmationLink is not null
            ? $"""
                <p>
                    Click the button below to confirm your email:
                </p>

                <p>
                    <a href="{confirmationLink}"
                       style="display:inline-block;padding:10px 20px;background-color:#0f6b52;color:#ffffff;text-decoration:none;border-radius:6px;">
                        Confirm your email
                    </a>
                </p>

                <p style="font-size:12px;color:#666;">
                    Or copy and paste this link into your browser:<br>
                    <span style="word-break:break-all;">{confirmationLink}</span>
                </p>
                """
            : $"""
                <p>
                    Please use the following confirmation token
                    to verify your email:
                </p>

                <p>
                    <strong>{confirmationToken}</strong>
                </p>

                <p>
                    User ID: {userId}
                </p>
                """;

        var body = $"""
            <!DOCTYPE html>
            <html>
            <body style="font-family: Arial, sans-serif;">
                <h2>Welcome to Gam3eya</h2>

                <p>
                    Thank you for creating your account.
                </p>

                {actionSection}

                <p>
                    If you did not create this account, you can ignore
                    this email.
                </p>
            </body>
            </html>
            """;

        await SendEmailAsync(
            toEmail,
            subject,
            body,
            cancellationToken);

        _logger.LogInformation(
            "Confirmation email sent successfully to {Email} for UserId {UserId}",
            toEmail,
            userId);
    }

    public async Task SendPasswordResetAsync(
        string toEmail,
        string userId,
        string resetToken,
        CancellationToken cancellationToken = default)
    {
        var subject = "Reset your Gam3eya password";

        var resetLink = TryBuildFrontendLink("reset-password", userId, resetToken);

        var actionSection = resetLink is not null
            ? $"""
                <p>
                    Click the button below to choose a new password:
                </p>

                <p>
                    <a href="{resetLink}"
                       style="display:inline-block;padding:10px 20px;background-color:#0f6b52;color:#ffffff;text-decoration:none;border-radius:6px;">
                        Reset your password
                    </a>
                </p>

                <p style="font-size:12px;color:#666;">
                    Or copy and paste this link into your browser:<br>
                    <span style="word-break:break-all;">{resetLink}</span>
                </p>
                """
            : $"""
                <p>
                    Your reset token is:
                </p>

                <p>
                    <strong>{resetToken}</strong>
                </p>

                <p>
                    User ID: {userId}
                </p>
                """;

        var body = $"""
            <!DOCTYPE html>
            <html>
            <body style="font-family: Arial, sans-serif;">
                <h2>Password Reset</h2>

                <p>
                    We received a request to reset your Gam3eya password.
                </p>

                {actionSection}

                <p>
                    If you did not request a password reset,
                    please ignore this email.
                </p>
            </body>
            </html>
            """;

        await SendEmailAsync(
            toEmail,
            subject,
            body,
            cancellationToken);

        _logger.LogInformation(
            "Password reset email sent successfully to {Email} for UserId {UserId}",
            toEmail,
            userId);
    }

    /// <summary>
    /// Builds an absolute link to the "my invitations" page on the
    /// frontend SPA with the invitation token attached as a query
    /// parameter, e.g. "https://app.example.com/invitations?token=..".
    /// That route is behind the auth guard, so an unauthenticated
    /// recipient is bounced to /login first and returned here afterwards
    /// (see ProtectedRoute / LoginPage's "from" redirect, which now
    /// preserves the query string for this reason).
    /// </summary>
    private string? TryBuildInvitationLink(string token)
    {
        if (string.IsNullOrWhiteSpace(_frontendSettings.BaseUrl) ||
            _frontendSettings.BaseUrl.Contains("REPLACE_WITH", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "FrontendSettings:BaseUrl is not configured; sending a link-less invitation " +
                "email with the raw code instead. Set FrontendSettings:BaseUrl so recipients " +
                "get a clickable link.");

            return null;
        }

        var baseUrl = _frontendSettings.BaseUrl.TrimEnd('/');

        return $"{baseUrl}/invitations?token={Uri.EscapeDataString(token)}";
    }

    public async Task SendStaffInvitationAsync(
        string toEmail,
        string firstName,
        string userId,
        string passwordSetupToken,
        IReadOnlyList<string> roleLabels,
        CancellationToken cancellationToken = default)
    {
        var subject = "تم إنشاء حسابك في فريق إدارة Gam3eya";

        // Names/labels end up inside HTML below - encode them (see SendGroupInvitationAsync).
        firstName = System.Net.WebUtility.HtmlEncode(firstName);
        var roles = System.Net.WebUtility.HtmlEncode(string.Join("، ", roleLabels));

        var link = TryBuildFrontendLink("reset-password", userId, passwordSetupToken);

        var actionSection = link is not null
            ? $"""
                <p>اضغط على الزرار ده عشان تختار كلمة المرور وتدخل على حسابك:</p>

                <p>
                    <a href="{link}"
                       style="display:inline-block;padding:10px 20px;background-color:#0f6b52;color:#ffffff;text-decoration:none;border-radius:6px;">
                        اختيار كلمة المرور
                    </a>
                </p>

                <p style="font-size:12px;color:#666;">
                    أو انسخ الرابط ده في المتصفح:<br>
                    <span style="word-break:break-all;">{link}</span>
                </p>
                """
            : $"""
                <p>كود إعداد كلمة المرور:</p>
                <p><strong>{passwordSetupToken}</strong></p>
                <p>User ID: {userId}</p>
                """;

        var body = $"""
            <!DOCTYPE html>
            <html dir="rtl">
            <body style="font-family: Arial, sans-serif;">
                <h2>أهلاً {firstName}</h2>

                <p>
                    تم إنشاء حساب لك في فريق إدارة Gam3eya بالأدوار التالية: <strong>{roles}</strong>.
                </p>

                {actionSection}

                <p style="font-size:12px;color:#666;">
                    الرابط ده شخصي وصالح لمدة محدودة. لو مش متوقع الرسالة دي، تجاهلها
                    وبلّغ مسئول النظام.
                </p>
            </body>
            </html>
            """;

        await SendEmailAsync(toEmail, subject, body, cancellationToken);

        _logger.LogInformation(
            "Staff invitation email sent to {Email} for UserId {UserId}",
            toEmail,
            userId);
    }

    public async Task SendGroupInvitationAsync(
        string toEmail,
        string inviteeFirstName,
        string groupName,
        string invitationToken,
        CancellationToken cancellationToken = default)
    {
        // Group names and first names are user-supplied and are interpolated into HTML below;
        // encode them so a name like "<a href=...>" cannot inject markup/links into mail we send.
        // (Subject stays plain text - MimeKit handles header encoding.)
        var subject = $"دعوة للانضمام إلى جمعية \"{groupName}\" على Gam3eya";
        groupName = System.Net.WebUtility.HtmlEncode(groupName);
        inviteeFirstName = System.Net.WebUtility.HtmlEncode(inviteeFirstName);

        var invitationLink = TryBuildInvitationLink(invitationToken);

        var actionSection = invitationLink is not null
            ? $"""
                <p>
                    اضغط على الزرار ده عشان تفتح الدعوة مباشرة جوه التطبيق
                    وتقدر تقبلها أو ترفضها:
                </p>

                <p>
                    <a href="{invitationLink}"
                       style="display:inline-block;padding:10px 20px;background-color:#0f6b52;color:#ffffff;text-decoration:none;border-radius:6px;">
                        عرض الدعوة
                    </a>
                </p>

                <p style="font-size:12px;color:#666;">
                    أو انسخ اللينك ده والصقه في المتصفح:<br>
                    <span style="word-break:break-all;">{invitationLink}</span>
                </p>

                <p style="font-size:12px;color:#666;">
                    لو مسجّل دخول بالفعل هتشوف الدعوة على طول، ولو لأ هيتم تحويلك
                    لتسجيل الدخول الأول وبعدين ترجع للدعوة تلقائيًا.
                </p>
                """
            : $"""
                <p>
                    كود الدعوة الخاص بك:
                </p>

                <p>
                    <strong>{invitationToken}</strong>
                </p>

                <p>
                    استخدم هذا الكود داخل التطبيق لقبول الدعوة أو رفضها.
                </p>
                """;

        var body = $"""
            <!DOCTYPE html>
            <html>
            <body style="font-family: Arial, sans-serif;">
                <h2>دعوة للانضمام إلى جمعية</h2>

                <p>
                    مرحبًا {inviteeFirstName}،
                </p>

                <p>
                    تمت دعوتك للانضمام إلى جمعية "<strong>{groupName}</strong>" على منصة Gam3eya.
                </p>

                {actionSection}

                <p>
                    الدعوة صالحة لمدة محدودة فقط.
                </p>

                <p>
                    إذا كنت لا تتوقع هذه الدعوة، يمكنك تجاهل هذا البريد.
                </p>
            </body>
            </html>
            """;

        await SendEmailAsync(
            toEmail,
            subject,
            body,
            cancellationToken);

        _logger.LogInformation(
            "Invitation email sent successfully to {Email} for Group {GroupName}",
            toEmail,
            groupName);
    }

    private async Task SendEmailAsync(
        string toEmail,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken)
    {
        var message = new MimeMessage();

        message.From.Add(
            new MailboxAddress(
                _emailSettings.FromName,
                _emailSettings.FromEmail));

        message.To.Add(
            MailboxAddress.Parse(toEmail));

        message.Subject = subject;

        message.Body = new BodyBuilder
        {
            HtmlBody = htmlBody
        }.ToMessageBody();

        using var smtpClient = new MailKit.Net.Smtp.SmtpClient();

        try
        {
            await smtpClient.ConnectAsync(
                _emailSettings.SmtpServer,
                _emailSettings.SmtpPort,
                SecureSocketOptions.StartTls,
                cancellationToken);

            await smtpClient.AuthenticateAsync(
                _emailSettings.SmtpUsername,
                _emailSettings.SmtpPassword,
                cancellationToken);

            await smtpClient.SendAsync(
                message,
                cancellationToken);

            await smtpClient.DisconnectAsync(
                true,
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to send email to {Email}",
                toEmail);

            throw;
        }
    }
}