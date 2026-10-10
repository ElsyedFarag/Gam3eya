namespace Gam3eya.Contracts.Constants;

/// <summary>
/// Everything a back-office user can be allowed to do. Controllers authorize
/// with <c>[Authorize(Policy = Permissions.X)]</c> (policies are registered
/// from <see cref="Permissions.All"/> in Program.cs) and handlers re-check with
/// <c>currentUser.HasPermission(Permissions.X)</c> - both read the SAME
/// role-to-permission table below, so they cannot disagree.
/// </summary>
public static class Permissions
{
    /// <summary>Any back-office role. Gate for "is this person staff at all".</summary>
    public const string Staff = "staff.access";

    /// <summary>Create staff accounts and change their roles. SuperAdmin only.</summary>
    public const string StaffManage = "staff.manage";

    public const string DashboardView = "dashboard.view";
    public const string UsersView = "users.view";
    public const string UsersManage = "users.manage";
    public const string GroupsView = "groups.view";
    public const string PlansView = "plans.view";
    public const string PlansManage = "plans.manage";
    public const string SubscriptionsView = "subscriptions.view";
    public const string SubscriptionsManage = "subscriptions.manage";
    public const string AnalyticsView = "analytics.view";
    public const string KycReview = "kyc.review";
    public const string WalletReview = "wallet.review";
    public const string WalletReconcile = "wallet.reconcile";
    public const string SupportHandle = "support.handle";
    public const string AuditView = "audit.view";
    public const string FeatureFlagsView = "featureflags.view";
    public const string FeatureFlagsManage = "featureflags.manage";
    public const string ImportManage = "import.manage";

    /// <summary>See the background-job health report (backlogs, stalled jobs).</summary>
    public const string MonitoringView = "monitoring.view";

    /// <summary>Send a test alert to verify Sentry alerting end to end. SuperAdmin only.</summary>
    public const string MonitoringManage = "monitoring.manage";

    public static readonly IReadOnlyList<string> All =
    [
        Staff, StaffManage, DashboardView, UsersView, UsersManage, GroupsView,
        PlansView, PlansManage, SubscriptionsView, SubscriptionsManage,
        AnalyticsView, KycReview, WalletReview, WalletReconcile, SupportHandle,
        AuditView, FeatureFlagsView, FeatureFlagsManage, ImportManage,
        MonitoringView, MonitoringManage,
    ];
}

/// <summary>
/// The role-to-permission table. Adding a role or moving a permission is a
/// change to THIS file only. Note the "User" role is not staff and has no
/// entry: a regular member has no back-office permission at all.
///
/// Deliberately NOT part of this table: the "an admin may act on any group /
/// payment" bypasses inside member-facing handlers (GroupAuthorizationGuard.
/// IsGlobalAdmin). Those stay SuperAdmin/Admin-only, so Finance, Support,
/// Compliance and Auditor never gain access to a group's money or members
/// through them.
/// </summary>
public static class StaffAccess
{
    private static readonly string[] AdminPermissions =
    [
        Permissions.Staff, Permissions.DashboardView, Permissions.UsersView,
        Permissions.UsersManage, Permissions.GroupsView, Permissions.PlansView,
        Permissions.SubscriptionsView, Permissions.AnalyticsView, Permissions.KycReview,
        Permissions.WalletReview, Permissions.WalletReconcile, Permissions.SupportHandle,
        Permissions.AuditView, Permissions.FeatureFlagsView, Permissions.ImportManage,
        Permissions.MonitoringView,
    ];

    private static readonly Dictionary<string, string[]> Table = new()
    {
        // Everything, including managing staff, plans, subscriptions and feature flags.
        [Roles.SuperAdmin] = [.. Permissions.All],

        // Day-to-day operator: everything except the SuperAdmin-only items
        // (staff management, plans, subscription changes, feature-flag edits).
        [Roles.Admin] = AdminPermissions,

        // Money desk: wallet withdrawals / top-ups / reconciliation.
        [Roles.Finance] =
        [
            Permissions.Staff, Permissions.DashboardView, Permissions.UsersView,
            Permissions.SubscriptionsView, Permissions.WalletReview, Permissions.WalletReconcile,
        ],

        // Support desk: tickets, plus read access to who/what the ticket is about.
        [Roles.Support] =
        [
            Permissions.Staff, Permissions.UsersView, Permissions.GroupsView, Permissions.SupportHandle,
        ],

        // Identity verification only.
        [Roles.Compliance] =
        [
            Permissions.Staff, Permissions.UsersView, Permissions.KycReview,
        ],

        // Read-only oversight: can see, can never change anything.
        [Roles.Auditor] =
        [
            Permissions.Staff, Permissions.DashboardView, Permissions.UsersView,
            Permissions.GroupsView, Permissions.PlansView, Permissions.SubscriptionsView,
            Permissions.AnalyticsView, Permissions.AuditView, Permissions.FeatureFlagsView,
            Permissions.MonitoringView,
        ],
    };

    /// <summary>All back-office roles, in the order they should be offered in a UI.</summary>
    public static readonly IReadOnlyList<string> StaffRoles =
    [
        Roles.SuperAdmin, Roles.Admin, Roles.Finance, Roles.Support, Roles.Compliance, Roles.Auditor,
    ];

    public static bool IsStaffRole(string? role) =>
        role is not null && Table.ContainsKey(role);

    public static IReadOnlyList<string> PermissionsOfRole(string role) =>
        Table.TryGetValue(role, out var permissions) ? permissions : [];

    /// <summary>Roles that carry <paramref name="permission"/> - what a policy's RequireRole uses.</summary>
    public static string[] RolesWith(string permission) =>
        Table.Where(kv => kv.Value.Contains(permission)).Select(kv => kv.Key).ToArray();

    public static IReadOnlyList<string> PermissionsOf(IEnumerable<string> roles) =>
        roles.Where(IsStaffRole)
             .SelectMany(PermissionsOfRole)
             .Distinct()
             .Order()
             .ToList();

    public static bool Has(IEnumerable<string> roles, string permission) =>
        roles.Any(r => Table.TryGetValue(r, out var p) && p.Contains(permission));
}
