using Gam3eya.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Domain.Entities;

public class ApplicationUser : IdentityUser<Guid>
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }

    /// <summary>
    /// Whether the account can currently sign in. New accounts are active by
    /// default; set this to <c>false</c> to suspend a user without deleting them.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Opt-out switch for WhatsApp/SMS delivery of important notifications
    /// (payment confirmations, installment reminders, etc.) - in-app
    /// notifications are unaffected either way. Defaults to on since most
    /// members in practice don't check the app daily, but requires a
    /// confirmed <see cref="IdentityUser{TKey}.PhoneNumber"/> to actually
    /// take effect - see <c>ExternalMessageDispatcher</c>.
    /// </summary>
    public bool ExternalNotificationsEnabled { get; set; } = true;

    /// <summary>
    /// Whether a failed WhatsApp delivery may fall back to a paid SMS.
    /// Off by default - WhatsApp delivery is effectively free per message
    /// while SMS has a real per-message cost, so falling back is an
    /// explicit opt-in rather than an automatic behavior.
    /// </summary>
    public bool SmsFallbackEnabled { get; set; } = false;

    /// <summary>
    /// When the last phone-verification OTP was sent - enforces a resend
    /// cooldown (see RequestPhoneVerificationCommandHandler) so a user (or
    /// an attacker who doesn't own the number) can't trigger unlimited paid
    /// SMS/WhatsApp sends to the same phone.
    /// </summary>
    public DateTime? PhoneVerificationLastSentAt { get; set; }

    /// <summary>
    /// When the last login-time 2FA SMS code was sent - enforces a resend
    /// cooldown on <c>POST /auth/2fa/resend</c> and <c>POST /auth/2fa/enable</c>,
    /// same rationale as <see cref="PhoneVerificationLastSentAt"/>. Kept as a
    /// separate field rather than reusing that one since the two flows
    /// (verifying a phone number vs. a login challenge) can be in progress
    /// independently and shouldn't throttle each other.
    /// </summary>
    public DateTime? TwoFactorCodeLastSentAt { get; set; }

    /// <summary>
    /// True when the account's second factor is an authenticator app (TOTP)
    /// rather than an SMS code. Only meaningful while
    /// <see cref="IdentityUser{TKey}.TwoFactorEnabled"/> is also true. The
    /// TOTP secret itself lives in Identity's own user-token store (see
    /// UserManager.GetAuthenticatorKeyAsync), not on this entity.
    /// </summary>
    public bool AuthenticatorEnabled { get; set; }

    /// <summary>
    /// When this user last accepted the Terms of Service / Privacy Policy,
    /// and which version they accepted (see
    /// Gam3eya.Contracts.Constants.LegalDocuments.CurrentTermsVersion).
    /// Null means "never accepted" - true for every account created
    /// before this feature existed, not just brand-new ones. A version
    /// mismatch (accepted an older version than current) is what drives
    /// re-prompting after a Terms update - see
    /// GetTermsStatusQueryHandler/LoginCommandHandler's
    /// RequiresTermsAcceptance flag.
    /// </summary>
    public DateTime? AcceptedTermsAt { get; set; }

    public string? AcceptedTermsVersion { get; set; }

    /// <summary>
    /// Relative URL (e.g. <c>/uploads/avatars/{userId}.jpg</c>) of the
    /// user's uploaded profile picture, served as a static file by the API
    /// - see <c>LocalAvatarStorageService</c>. Null means no picture has
    /// been uploaded yet, in which case the frontend falls back to an
    /// initials avatar. Always an app-relative path, never an absolute
    /// URL, so it keeps working across environments (local/staging/prod)
    /// without needing to store a host.
    /// </summary>
    public string? ProfilePictureUrl { get; set; }

    /// <summary>
    /// When this account was anonymized via self-service deletion (see
    /// RequestAccountDeletionCommand) - null for every normal account.
    /// Deliberately separate from <see cref="IsActive"/> (which an admin
    /// toggles back and forth for ordinary suspensions): once this is
    /// set, FirstName/LastName/Email/PhoneNumber/ProfilePictureUrl have
    /// already been overwritten with anonymized values, so there is no
    /// "reactivate" path back from it the way there is for a plain
    /// suspension - IsActive is also set to false alongside this, which
    /// is what actually blocks sign-in (see LoginCommandHandler); this
    /// field only records *why*/*when*, for support/audit purposes.
    /// The row itself is kept, not hard-deleted, because it's still
    /// referenced by this user's historical Payments/Installments/
    /// AuditLogs - see the domain's "no deletion of financial records"
    /// rule.
    /// </summary>
    public DateTime? DeletedAt { get; set; }

    /// <summary>
    /// Denormalized cache of this user's latest KycVerification row's
    /// Status - see that entity's doc comment for why it's cached here
    /// rather than always queried fresh. Defaults to NotSubmitted, not
    /// Pending - a brand-new account hasn't started KYC at all yet.
    /// </summary>
    public KycStatus KycStatus { get; set; } = KycStatus.NotSubmitted;
}
