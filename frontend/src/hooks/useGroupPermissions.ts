import { useAuthStore } from '../store/authStore';
import type { GroupMemberRole, GroupResponse } from '../lib/types';

const MANAGE_ROLES: GroupMemberRole[] = ['Owner', 'Manager'];
const RECORD_PAYMENT_ROLES: GroupMemberRole[] = ['Owner', 'Manager', 'Collector'];

/**
 * Mirrors the server-side authorization rules (GroupAuthorizationGuard /
 * PaymentAuthorizationGuard) so the UI can hide actions the API would
 * reject anyway, instead of firing doomed requests that just clutter the
 * network tab and the server logs with 403/404s.
 *
 * This is a UX convenience only - the backend re-checks everything on
 * every request and stays the real source of truth.
 */
export function useGroupPermissions(group: Pick<GroupResponse, 'currentUserRole'> | undefined | null) {
  const isGlobalAdmin = useAuthStore((s) => s.isGlobalAdmin());
  const userId = useAuthStore((s) => s.user?.userId);
  const role = group?.currentUserRole ?? null;

  const isManager = isGlobalAdmin || (!!role && MANAGE_ROLES.includes(role));
  const canRecordPayments = isGlobalAdmin || (!!role && RECORD_PAYMENT_ROLES.includes(role));

  return {
    /** الدور الفعلي للمستخدم الحالي جوه الجمعية دي (null لو مش عضو). */
    role,
    /** Owner/Manager (أو أدمن عام) - إدارة الجمعية، الأعضاء، القرعة، الدعوات، المستحقات. */
    isManager,
    /** Owner/Manager/Collector - تسجيل دفعات. */
    canRecordPayments,
    /** تقييم الثقة بيتعرض بس لصاحبه، أو لـ Owner/Manager، أو أدمن عام. */
    canViewTrustScoreOf: (targetUserId: string) => isManager || userId === targetUserId,
    /** طلب ضامن مسموح لـ Owner/Manager، أو للعضو نفسه لضمان حسابه. */
    canRequestGuarantorFor: (targetUserId: string) => isManager || userId === targetUserId,
  };
}
