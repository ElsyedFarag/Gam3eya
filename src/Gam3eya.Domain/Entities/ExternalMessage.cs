using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// Outbox row for a WhatsApp/SMS message: created synchronously (a cheap
/// DB insert, no external call) whenever a handler wants a notification to
/// also reach the member outside the app, and delivered later by
/// <c>ExternalMessageDispatcherBackgroundService</c> calling Twilio. This
/// decouples the business transaction (payment recorded, reminder due,
/// etc.) from an external HTTP call that could be slow or fail - a Twilio
/// outage should never be able to roll back a payment.
/// </summary>
public class ExternalMessage : BaseAuditableEntity
{
    public Guid UserId { get; set; }
    public ExternalMessageChannel Channel { get; set; }
    public ExternalMessageStatus Status { get; set; } = ExternalMessageStatus.Pending;

    /// <summary>E.164 phone number, captured at enqueue time so a later change to the user's phone doesn't retroactively redirect an already-queued message.</summary>
    public string PhoneNumber { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public int AttemptCount { get; set; }
    public string? LastError { get; set; }
    public DateTime? SentAt { get; set; }

    /// <summary>
    /// True for a Sms row that only exists because the corresponding
    /// WhatsApp attempt failed and the user opted into SmsFallbackEnabled -
    /// guards against a fallback message itself ever generating another
    /// fallback (there is no channel after Sms).
    /// </summary>
    public bool IsFallback { get; set; }

    public ApplicationUser User { get; set; } = null!;
}
