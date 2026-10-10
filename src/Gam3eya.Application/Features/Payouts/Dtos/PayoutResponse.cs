using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Payouts.Dtos
{
    public record PayoutResponse(
        Guid Id,
        Guid GroupId,
        Guid GroupCycleId,
        int CycleNumber,
        Guid BeneficiaryMemberId,
        Guid BeneficiaryUserId,
        string? BeneficiaryFirstName,
        string? BeneficiaryLastName,
        decimal Amount,
        DateTime PayoutDate,
        string Status,
        string PaymentMethod,
        string? ReferenceNumber,
        string? Notes,
        string? RecipientWalletNumber,
        Guid? RecordedByUserId,
        string? RecordedByName,
        DateTime? CancelledAt,
        string? CancellationReason,
        DateTime CreatedAt,
        DateTime? UpdatedAt);

    /// <summary>
    /// Marks a Pending payout as actually disbursed - straight into the
    /// beneficiary's wallet (see PayoutWalletCredit), no payment method
    /// or reference number to provide anymore. PayoutDate defaults to
    /// now when omitted. The caller executing this becomes the payout's
    /// RecordedByUserId - who confirmed the money actually moved.
    /// </summary>
    public record PayPayoutRequest(string? Notes, DateTime? PayoutDate);

    /// <summary>
    /// Cancels a Pending payout instead of deleting it. Only Pending
    /// payouts can be cancelled - a Paid one needs a formal correction, not
    /// a Cancel. A reason is mandatory for the audit trail.
    /// </summary>
    public record CancelPayoutRequest(string Reason);

    /// <summary>Query parameters for GET /api/groups/{groupId}/payouts.</summary>
    public record GroupPayoutQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        public PayoutStatus? Status { get; init; }

        public Guid? CycleId { get; init; }

        public Guid? BeneficiaryMemberId { get; init; }
    }
}
