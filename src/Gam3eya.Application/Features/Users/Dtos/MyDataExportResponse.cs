namespace Gam3eya.Application.Features.Users.Dtos
{
    /// <summary>
    /// Everything this app holds about one user, in one document - the
    /// GDPR/data-portability counterpart to
    /// RequestAccountDeletionCommand's "right to erasure". Deliberately
    /// flat DTOs (no navigation back to Group/GroupMember objects) so
    /// the JSON this serializes to is self-contained and readable
    /// without cross-referencing IDs against anything else - group/
    /// member names are inlined by GetMyDataExportQueryHandler instead
    /// of just IDs.
    /// </summary>
    public record MyDataExportResponse(
        DateTime GeneratedAt,
        MyDataExportProfile Profile,
        IReadOnlyList<MyDataExportMembership> Memberships,
        IReadOnlyList<MyDataExportPayment> Payments,
        IReadOnlyList<MyDataExportInstallment> Installments,
        IReadOnlyList<MyDataExportPayout> Payouts,
        IReadOnlyList<MyDataExportNotification> Notifications);

    public record MyDataExportProfile(
        Guid Id,
        string FirstName,
        string LastName,
        string Email,
        string? PhoneNumber,
        DateTime CreatedAt,
        DateTime? LastLoginAt);

    public record MyDataExportMembership(
        string GroupName,
        string Role,
        string Status,
        DateTime JoinDate,
        decimal ContributionAmount);

    public record MyDataExportPayment(
        string GroupName,
        decimal Amount,
        DateTime PaymentDate,
        string PaymentMethod,
        string? ReferenceNumber,
        bool IsReversed);

    public record MyDataExportInstallment(
        string GroupName,
        decimal Amount,
        decimal PaidAmount,
        string Status,
        DateTime DueDate,
        DateTime? PaidAt);

    public record MyDataExportPayout(
        string GroupName,
        decimal Amount,
        DateTime PayoutDate,
        string Status,
        string PaymentMethod);

    public record MyDataExportNotification(
        string Title,
        string Message,
        DateTime CreatedAt,
        bool IsRead);
}
