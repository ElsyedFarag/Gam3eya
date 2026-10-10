using Gam3eya.Application.Common.Interfaces;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// Replaces the real SMTP EmailService in the test host. Without it every flow that
/// sends mail tries to reach smtp.gmail.com with placeholder credentials: slow, dependent
/// on the network, and the failure mode is not under the test's control.
/// Records what would have been sent; set <see cref="FailWith"/> to simulate an SMTP outage.
/// </summary>
public sealed class FakeEmailService : IEmailService
{
    public sealed record SentEmail(string Kind, string To, string? FirstName, IReadOnlyList<string> Extras);

    private readonly object _gate = new();
    private readonly List<SentEmail> _sent = new();

    /// <summary>When set, every send throws it (and records nothing).</summary>
    public Exception? FailWith { get; set; }

    public IReadOnlyList<SentEmail> Sent
    {
        get { lock (_gate) return _sent.ToList(); }
    }

    private Task Record(string kind, string to, string? firstName, params string[] extras)
    {
        if (FailWith is not null) throw FailWith;
        lock (_gate) _sent.Add(new SentEmail(kind, to, firstName, extras));
        return Task.CompletedTask;
    }

    public Task SendEmailConfirmationAsync(string toEmail, string userId, string confirmationToken, CancellationToken cancellationToken = default)
        => Record("EmailConfirmation", toEmail, null);

    public Task SendPasswordResetAsync(string toEmail, string userId, string resetToken, CancellationToken cancellationToken = default)
        => Record("PasswordReset", toEmail, null);

    public Task SendStaffInvitationAsync(string toEmail, string firstName, string userId, string passwordSetupToken, IReadOnlyList<string> roleLabels, CancellationToken cancellationToken = default)
        => Record("StaffInvitation", toEmail, firstName, [.. roleLabels]);

    public Task SendGroupInvitationAsync(string toEmail, string inviteeFirstName, string groupName, string invitationToken, CancellationToken cancellationToken = default)
        => Record("GroupInvitation", toEmail, inviteeFirstName, groupName);
}
