using Gam3eya.Contracts.Constants;

namespace Gam3eya.Application.Features.StaffAccounts.Dtos;

public record StaffMemberDto(
    Guid Id,
    string FullName,
    string FirstName,
    string LastName,
    string Email,
    string? PhoneNumber,
    bool IsActive,
    bool EmailConfirmed,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    DateTime CreatedAt,
    DateTime? LastLoginAt);

public record StaffRoleInfo(
    string Role,
    string Label,
    string Description,
    IReadOnlyList<string> Permissions);

/// <summary>What the signed-in back-office user may do - the admin UI uses it to show only allowed screens.</summary>
public record StaffAccessResponse(
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions);

public record CreateStaffRequest(
    string Email,
    string FirstName,
    string LastName,
    string? PhoneNumber,
    IReadOnlyList<string> Roles);

/// <param name="InvitationEmailSent">
/// False when the account was created but the email could not be sent (SMTP trouble).
/// The account exists either way; the SuperAdmin can use "resend invitation".
/// </param>
public record CreateStaffResult(Guid Id, bool InvitationEmailSent);

public record SetStaffRolesRequest(IReadOnlyList<string> Roles);

/// <summary>Arabic labels/descriptions for the roles - shown in the staff UI and in the invitation email.</summary>
public static class StaffRoleCatalog
{
    private static readonly Dictionary<string, (string Label, string Description)> Info = new()
    {
        [Roles.SuperAdmin] = ("مسئول النظام",
            "كل الصلاحيات: إدارة فريق الإدارة وتوزيع الأدوار، الباقات والاشتراكات، الميزات، وكل شاشات الإدارة."),
        [Roles.Admin] = ("مشرف عام",
            "إدارة يومية لكل الشاشات (المستخدمون، الجمعيات، الدعم، الهوية، المحافظ، الاستيراد) بدون إدارة الموظفين أو تعديل الباقات والاشتراكات والميزات."),
        [Roles.Finance] = ("مسئول مالي",
            "مراجعة طلبات سحب المحفظة وشحن إنستاباي وتقرير تطابق المحافظ، مع اللوحة العامة وعرض الاشتراكات."),
        [Roles.Support] = ("الدعم الفني",
            "الرد على تذاكر الدعم وتغيير حالتها، مع عرض المستخدمين والجمعيات للرجوع إليها."),
        [Roles.Compliance] = ("مسئول توثيق الهوية",
            "مراجعة طلبات توثيق الهوية (KYC) وقبولها أو رفضها، مع عرض المستخدمين."),
        [Roles.Auditor] = ("مراجع (قراءة فقط)",
            "اطلاع على اللوحة والتقارير وسجل المراجعة والمستخدمين والجمعيات والاشتراكات دون أي تعديل."),
    };

    public static string LabelOf(string role) =>
        Info.TryGetValue(role, out var i) ? i.Label : role;

    public static IReadOnlyList<StaffRoleInfo> All() =>
        StaffAccess.StaffRoles
            .Select(r => new StaffRoleInfo(
                r, LabelOf(r),
                Info.TryGetValue(r, out var i) ? i.Description : string.Empty,
                StaffAccess.PermissionsOfRole(r)))
            .ToList();
}
