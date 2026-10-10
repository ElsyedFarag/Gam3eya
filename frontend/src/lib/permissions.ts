/**
 * Back-office roles and permission names. DISPLAY ONLY: the server decides what each role may do
 * (Contracts/Constants/StaffAccess.cs) and returns the signed-in person's effective permissions from
 * GET /admin/access - this file just names them so the UI can hide screens that would answer 403.
 * Hiding a link is a courtesy; the API still enforces every permission on every endpoint.
 */
export const STAFF_ROLES = ['SuperAdmin', 'Admin', 'Finance', 'Support', 'Compliance', 'Auditor'] as const;

export const P = {
  Staff: 'staff.access',
  StaffManage: 'staff.manage',
  DashboardView: 'dashboard.view',
  UsersView: 'users.view',
  UsersManage: 'users.manage',
  GroupsView: 'groups.view',
  PlansView: 'plans.view',
  PlansManage: 'plans.manage',
  SubscriptionsView: 'subscriptions.view',
  SubscriptionsManage: 'subscriptions.manage',
  AnalyticsView: 'analytics.view',
  KycReview: 'kyc.review',
  WalletReview: 'wallet.review',
  WalletReconcile: 'wallet.reconcile',
  SupportHandle: 'support.handle',
  AuditView: 'audit.view',
  FeatureFlagsView: 'featureflags.view',
  FeatureFlagsManage: 'featureflags.manage',
  ImportManage: 'import.manage',
  MonitoringView: 'monitoring.view',
  MonitoringManage: 'monitoring.manage',
} as const;

export type Permission = (typeof P)[keyof typeof P];

export function hasStaffRole(roles: readonly string[] | null | undefined): boolean {
  return !!roles && roles.some((r) => (STAFF_ROLES as readonly string[]).includes(r));
}
