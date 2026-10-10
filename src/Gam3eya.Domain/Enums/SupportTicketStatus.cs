namespace Gam3eya.Domain.Enums;

/// <summary>
/// Open → InProgress (a staff member picked it up) ⇄ WaitingForCustomer
/// (staff replied, ball is in the member's court) → Resolved (staff says
/// it's done) → Closed (final). A member replying to a Resolved or
/// WaitingForCustomer ticket moves it back to Open; Closed is terminal for
/// the member (they open a new ticket), but staff can still reopen it.
/// </summary>
public enum SupportTicketStatus
{
    Open,
    InProgress,
    WaitingForCustomer,
    Resolved,
    Closed
}
