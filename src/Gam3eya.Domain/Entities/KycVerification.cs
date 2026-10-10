using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// One identity-verification submission (national ID front/back photos).
/// A full history, not a single mutable row on ApplicationUser - a
/// Rejected submission is kept as-is and the user submits a *new* row
/// to try again, the same "never silently correct a past record"
/// principle as CashPaymentRequest. ApplicationUser.KycStatus is a
/// denormalized cache of "what does the latest row here say", kept in
/// sync by SubmitKycVerificationCommand/ReviewKycVerificationCommand,
/// purely so every other part of the app that needs a quick
/// "is this user verified" check doesn't have to query this table and
/// figure out which row is latest.
/// </summary>
public class KycVerification : BaseAuditableEntity
{
    public Guid UserId { get; set; }

    public KycStatus Status { get; set; } = KycStatus.Pending;

    /// <summary>Storage key for the front-of-ID photo - see IKycDocumentStorageService. Never a public URL (unlike ProfilePictureUrl): government ID photos are only ever served through GetKycDocumentQuery's owner-or-admin authorization check.</summary>
    public string FrontDocumentKey { get; set; } = string.Empty;

    /// <summary>Storage key for the back-of-ID photo - see FrontDocumentKey.</summary>
    public string BackDocumentKey { get; set; } = string.Empty;

    /// <summary>Full name as printed on the ID, self-reported by the submitter - compared by the reviewing admin against the account's own FirstName/LastName and against the photo itself, not validated automatically.</summary>
    public string? FullNameOnId { get; set; }

    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;

    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? RejectionReason { get; set; }

    public ApplicationUser User { get; set; } = null!;
    public ApplicationUser? ReviewedByUser { get; set; }
}
