namespace Gam3eya.Application.Common.Models
{
    public record PaymentReceiptAllocationLine(int CycleNumber, decimal AllocatedAmount);

    /// <summary>
    /// Everything the receipt PDF service needs to render a payment
    /// receipt. Built by the handler from the domain data so the PDF
    /// service itself stays free of EF/repository concerns - it only
    /// knows how to lay out a receipt, not how to fetch one.
    /// </summary>
    public record PaymentReceiptData(
        Guid PaymentId,
        string GroupName,
        string Currency,
        string MemberFirstName,
        string MemberLastName,
        decimal Amount,
        DateTime PaymentDate,
        string PaymentMethod,
        string? ReferenceNumber,
        string? Notes,
        string RecordedByName,
        bool IsReversed,
        DateTime? ReversedAt,
        IReadOnlyList<PaymentReceiptAllocationLine> Allocations,
        DateTime GeneratedAt);
}
