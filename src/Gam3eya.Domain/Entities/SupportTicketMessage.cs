using Gam3eya.Domain.Common;

namespace Gam3eya.Domain.Entities;

public class SupportTicketMessage : BaseAuditableEntity
{
    public Guid TicketId { get; set; }

    public Guid SenderUserId { get; set; }

    public string Body { get; set; } = null!;

    /// <summary>True when written by support staff rather than the ticket's owner.</summary>
    public bool IsFromStaff { get; set; }

    /// <summary>
    /// Staff-only note (e.g. "checked the wallet ledger, nothing wrong on
    /// our side"). Never returned to the ticket's owner and never triggers
    /// a notification to them - see GetSupportTicketQueryHandler and
    /// ReplyToSupportTicketCommandHandler.
    /// </summary>
    public bool IsInternalNote { get; set; }

    public SupportTicket Ticket { get; set; } = null!;

    public ApplicationUser Sender { get; set; } = null!;
}
