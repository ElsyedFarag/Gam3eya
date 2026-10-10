using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// Outbox row for a group-invitation email. Same idea as
/// <see cref="ExternalMessage"/>: the handler that creates an invitation
/// (notably the bulk Excel import, which can create up to 200 at once)
/// only inserts a cheap row here inside its own transaction, and
/// <c>InvitationEmailDispatcherBackgroundService</c> sends the actual SMTP
/// mail later in small batches. A slow or failing mail server therefore can
/// never roll back or stall an import, and a crash between "invitation
/// saved" and "email sent" loses nothing - the row is still Pending.
///
/// Only the InvitationId is stored (not the token/name): the sender reloads
/// the invitation at send time, so a revoked/accepted/expired invitation is
/// skipped instead of mailing a dead link.
/// </summary>
public class InvitationEmailOutbox : BaseAuditableEntity
{
    public Guid InvitationId { get; set; }

    public ExternalMessageStatus Status { get; set; } = ExternalMessageStatus.Pending;

    public int AttemptCount { get; set; }

    public string? LastError { get; set; }

    public DateTime? SentAt { get; set; }

    public Invitation Invitation { get; set; } = null!;
}
