using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Payments.Dtos
{
    public record PaymentAllocationResponse(
        Guid Id,
        Guid InstallmentId,
        int CycleNumber,
        decimal AllocatedAmount);

    public record PaymentResponse(
        Guid Id,
        Guid GroupId,
        Guid GroupMemberId,
        string? MemberFirstName,
        string? MemberLastName,
        decimal Amount,
        DateTime PaymentDate,
        string PaymentMethod,
        string? ReferenceNumber,
        string? Notes,
        Guid RecordedByUserId,
        string? RecordedByName,
        bool IsReversed,
        DateTime? ReversedAt,
        string? ReversalReason,
        IReadOnlyList<PaymentAllocationResponse> Allocations,
        DateTime CreatedAt,
        DateTime? UpdatedAt);

    /// <summary>
    /// One line of a payment's split across installments, e.g. Payment=2000
    /// -> Installment#5=1000 + Installment#6=1000. Every amount here is
    /// re-validated server-side against the installment's actual remaining
    /// balance - the client only proposes the split, it never dictates it.
    /// </summary>
    public record PaymentAllocationRequestItem(Guid InstallmentId, decimal Amount);

    public record CreatePaymentRequest(
        Guid GroupId,
        Guid GroupMemberId,
        decimal Amount,
        DateTime? PaymentDate,
        PaymentMethod PaymentMethod,
        string? ReferenceNumber,
        string? Notes,
        IReadOnlyList<PaymentAllocationRequestItem> Allocations);

    /// <summary>Request body for POST /api/payments/gateway/paymob/initiate.</summary>
    public record InitiateGatewayPaymentRequest(
        Guid GroupId,
        Guid GroupMemberId,
        decimal Amount,
        IReadOnlyList<PaymentAllocationRequestItem> Allocations);

    /// <summary>
    /// Every reversal is a sensitive financial correction, so a reason is
    /// required and always lands in the AuditLog - reversal replaces Delete
    /// for payments, per the project's business rules.
    /// </summary>
    public record ReversePaymentRequest(string Reason);

    /// <summary>Query parameters for GET /api/groups/{groupId}/payments.</summary>
    public record GroupPaymentQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        public Guid? MemberId { get; init; }

        public PaymentMethod? PaymentMethod { get; init; }

        public bool? IsReversed { get; init; }

        public DateTime? From { get; init; }

        public DateTime? To { get; init; }
    }

    /// <summary>Query parameters for GET /api/members/{memberId}/payments.</summary>
    public record MemberPaymentQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        public PaymentMethod? PaymentMethod { get; init; }

        public bool? IsReversed { get; init; }

        public DateTime? From { get; init; }

        public DateTime? To { get; init; }
    }
}
