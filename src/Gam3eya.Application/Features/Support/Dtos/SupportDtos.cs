using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Support.Dtos;

// ---- Requests (bound from the request body / query string) ----

public record CreateSupportTicketRequest(
    string Subject,
    SupportTicketCategory Category,
    string Message);

public record ReplySupportTicketRequest(
    string Body,
    bool IsInternalNote = false);

public record RateSupportTicketRequest(
    int Rating,
    string? Comment);

public record UpdateSupportTicketRequest(
    SupportTicketStatus? Status,
    SupportTicketPriority? Priority,
    Guid? AssignedToUserId,
    bool ClearAssignment = false);

public record SupportTicketsQueryParameters
{
    public int PageNumber { get; init; } = 1;

    public int PageSize { get; init; } = 20;

    public SupportTicketStatus? Status { get; init; }
}

public record AdminSupportTicketsQueryParameters
{
    public int PageNumber { get; init; } = 1;

    public int PageSize { get; init; } = 20;

    public SupportTicketStatus? Status { get; init; }

    public SupportTicketPriority? Priority { get; init; }

    public SupportTicketCategory? Category { get; init; }

    /// <summary>"me" or "unassigned" - anything else (or absent) means no assignee filter.</summary>
    public string? Assignee { get; init; }

    public string? Search { get; init; }
}

// ---- Responses ----

public record SupportTicketListItem(
    Guid Id,
    int Number,
    string TicketNumber,
    string Subject,
    SupportTicketCategory Category,
    SupportTicketPriority Priority,
    SupportTicketStatus Status,
    DateTime CreatedAt,
    DateTime LastMessageAt,
    bool LastMessageFromStaff,
    int? Rating);

public record AdminSupportTicketListItem(
    Guid Id,
    int Number,
    string TicketNumber,
    string Subject,
    SupportTicketCategory Category,
    SupportTicketPriority Priority,
    SupportTicketStatus Status,
    DateTime CreatedAt,
    DateTime LastMessageAt,
    bool LastMessageFromStaff,
    int? Rating,
    Guid UserId,
    string UserFullName,
    string? UserEmail,
    Guid? AssignedToUserId,
    string? AssignedToName);

public record SupportMessageResponse(
    Guid Id,
    Guid SenderUserId,
    string SenderName,
    bool IsFromStaff,
    bool IsInternalNote,
    string Body,
    DateTime CreatedAt);

public record SupportTicketDetailResponse(
    Guid Id,
    int Number,
    string TicketNumber,
    string Subject,
    SupportTicketCategory Category,
    SupportTicketPriority Priority,
    SupportTicketStatus Status,
    DateTime CreatedAt,
    DateTime LastMessageAt,
    DateTime? ResolvedAt,
    DateTime? ClosedAt,
    int? Rating,
    string? RatingComment,
    Guid UserId,
    string UserFullName,
    // Contact details are staff-only: null in the member's own view of their ticket.
    string? UserEmail,
    string? UserPhoneNumber,
    Guid? AssignedToUserId,
    string? AssignedToName,
    IReadOnlyList<SupportMessageResponse> Messages);

public record CreatedSupportTicketResponse(Guid Id, int Number, string TicketNumber);

public record SupportStatsResponse(
    int Open,
    int InProgress,
    int WaitingForCustomer,
    int Resolved,
    int Closed,
    /// <summary>Open + InProgress tickets with nobody assigned - the "needs a first owner" queue.</summary>
    int UnassignedActive,
    double? AverageRating,
    int RatedCount);
