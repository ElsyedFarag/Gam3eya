using Gam3eya.Application.Features.Payments.Dtos;

namespace Gam3eya.Application.Features.CashPaymentRequests.Dtos
{
    public record CashPaymentRequestAllocationResponse(
        Guid InstallmentId,
        int CycleNumber,
        decimal Amount);

    public record CashPaymentRequestResponse(
        Guid Id,
        Guid GroupId,
        string GroupName,
        string GroupCurrency,
        Guid GroupMemberId,
        string? MemberFirstName,
        string? MemberLastName,
        Guid RequestedByUserId,
        string? RequestedByName,
        decimal Amount,
        string? Notes,
        string Status,
        IReadOnlyList<CashPaymentRequestAllocationResponse> Allocations,
        Guid? PaymentId,
        Guid? ConfirmedByUserId,
        string? ConfirmedByName,
        DateTime? ConfirmedAt,
        Guid? RejectedByUserId,
        string? RejectedByName,
        DateTime? RejectedAt,
        string? RejectionReason,
        DateTime? CancelledAt,
        DateTime CreatedAt);

    /// <summary>Request body for POST /api/groups/{groupId}/cash-payment-requests.</summary>
    public record CreateCashPaymentRequestRequest(
        Guid GroupMemberId,
        decimal Amount,
        string? Notes,
        IReadOnlyList<PaymentAllocationRequestItem> Allocations);

    /// <summary>Request body for POST /api/cash-payment-requests/{id}/reject.</summary>
    public record RejectCashPaymentRequestRequest(string Reason);

    /// <summary>Query parameters for GET /api/groups/{groupId}/cash-payment-requests.</summary>
    public record GroupCashPaymentRequestQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        /// <summary>Defaults to showing only PendingConfirmation - the collector's/manager's queue - when omitted.</summary>
        public string? Status { get; init; }
    }
}
