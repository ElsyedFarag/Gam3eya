using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Reports.Dtos
{
    // ---- GET /api/reports/groups/{groupId} ----

    public record GroupSummaryReportResponse(
        Guid GroupId,
        string GroupName,
        string Status,
        decimal ContributionAmount,
        string Frequency,
        string Currency,
        DateTime StartDate,
        DateTime? EndDate,
        int TotalMembers,
        int ActiveMembers,
        int TotalCycles,
        int CompletedCycles,
        decimal TotalCollected,
        decimal TotalOutstanding,
        decimal TotalPayouts,
        int OverdueInstallmentsCount,
        decimal CompletionPercentage);

    // ---- GET /api/reports/groups/{groupId}/financial ----

    public record GroupFinancialReportQueryParameters
    {
        public DateTime? From { get; init; }

        public DateTime? To { get; init; }
    }

    public record GroupFinancialReportResponse(
        Guid GroupId,
        DateTime? From,
        DateTime? To,
        decimal TotalCollected,
        int PaymentsCount,
        decimal TotalReversed,
        int ReversedPaymentsCount,
        decimal TotalOutstanding,
        decimal TotalPayouts,
        int PayoutsCount,
        decimal CollectionRatePercentage,
        IReadOnlyDictionary<string, decimal> CollectedByPaymentMethod);

    // ---- GET /api/reports/groups/{groupId}/members ----

    public record GroupMembersReportQueryParameters
    {
        public Guid? MemberId { get; init; }

        public GroupMemberStatus? Status { get; init; }
    }

    public record MemberReportLine(
        Guid MemberId,
        string? FirstName,
        string? LastName,
        string Role,
        string Status,
        int CollectionOrder,
        DateTime JoinDate,
        decimal ContributionAmount,
        decimal TotalDue,
        decimal TotalPaid,
        decimal TotalOutstanding,
        int OverdueInstallmentsCount,
        bool HasReceivedPayout);

    public record GroupMembersReportResponse(
        Guid GroupId,
        int TotalCount,
        IReadOnlyList<MemberReportLine> Members);

    // ---- GET /api/reports/groups/{groupId}/installments ----

    public record GroupInstallmentsReportQueryParameters
    {
        public DateTime? From { get; init; }

        public DateTime? To { get; init; }

        public InstallmentStatus? Status { get; init; }

        public Guid? MemberId { get; init; }
    }

    public record InstallmentReportLine(
        Guid InstallmentId,
        int CycleNumber,
        Guid MemberId,
        string? MemberFirstName,
        string? MemberLastName,
        decimal Amount,
        decimal PaidAmount,
        decimal RemainingAmount,
        string Status,
        DateTime DueDate,
        DateTime? PaidAt);

    public record GroupInstallmentsReportResponse(
        Guid GroupId,
        decimal TotalAmount,
        decimal TotalPaid,
        decimal TotalRemaining,
        IReadOnlyDictionary<string, int> CountByStatus,
        IReadOnlyList<InstallmentReportLine> Items);

    // ---- GET /api/reports/groups/{groupId}/overdue ----

    public record GroupOverdueReportQueryParameters
    {
        public Guid? MemberId { get; init; }
    }

    public record OverdueInstallmentReportLine(
        Guid InstallmentId,
        int CycleNumber,
        Guid MemberId,
        string? MemberFirstName,
        string? MemberLastName,
        decimal Amount,
        decimal PaidAmount,
        decimal RemainingAmount,
        DateTime DueDate,
        int DaysOverdue);

    public record GroupOverdueReportResponse(
        Guid GroupId,
        int OverdueCount,
        int AffectedMembersCount,
        decimal TotalOverdueAmount,
        IReadOnlyList<OverdueInstallmentReportLine> Items);

    // ---- GET /api/reports/groups/{groupId}/payouts ----

    public record GroupPayoutsReportQueryParameters
    {
        public DateTime? From { get; init; }

        public DateTime? To { get; init; }

        public PayoutStatus? Status { get; init; }
    }

    public record PayoutReportLine(
        Guid PayoutId,
        int CycleNumber,
        Guid BeneficiaryMemberId,
        string? BeneficiaryFirstName,
        string? BeneficiaryLastName,
        decimal Amount,
        string Status,
        DateTime PayoutDate);

    public record GroupPayoutsReportResponse(
        Guid GroupId,
        decimal TotalPaid,
        int PaidCount,
        decimal TotalPending,
        int PendingCount,
        decimal TotalCancelled,
        int CancelledCount,
        IReadOnlyList<PayoutReportLine> Items);

    // ---- GET /api/reports/members/{memberId} ----

    public record MemberReportResponse(
        Guid MemberId,
        Guid GroupId,
        string GroupName,
        string? FirstName,
        string? LastName,
        string Role,
        string Status,
        int CollectionOrder,
        DateTime JoinDate,
        decimal ContributionAmount,
        int TotalInstallments,
        int PaidInstallmentsCount,
        int PartiallyPaidInstallmentsCount,
        int OverdueInstallmentsCount,
        int PendingInstallmentsCount,
        decimal TotalDue,
        decimal TotalPaid,
        decimal TotalOutstanding,
        int PaymentsCount,
        decimal TotalPaymentsAmount,
        bool HasReceivedPayout,
        decimal? PayoutAmount,
        DateTime? PayoutDate);
}
