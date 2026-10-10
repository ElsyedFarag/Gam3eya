import { Navigate, Outlet } from 'react-router-dom';
import { Lock } from 'lucide-react';
import { Card } from '../ui/Card';
import { EmptyState, Spinner } from '../ui/Feedback';
import { useStaffAccess } from '../../hooks/useStaffAccess';
import type { Permission } from '../../lib/permissions';

/**
 * Route guard for back-office pages. Non-staff go back to their dashboard; staff without this
 * particular permission see a clear "no access" message instead of a page full of 403 errors.
 * Cosmetic only - the API enforces the same permission on every call.
 */
export function RequirePermission({ permission }: { permission: Permission }) {
  const { isStaff, isLoading, can } = useStaffAccess();

  if (!isStaff) return <Navigate to="/dashboard" replace />;
  if (isLoading) return <Spinner />;

  if (!can(permission)) {
    return (
      <Card>
        <EmptyState
          icon={<Lock className="size-6 text-nile-500" />}
          title="ليس لديك صلاحية لفتح هذه الصفحة"
          description="لو محتاج الوصول لها، اطلب من مسئول النظام إضافة الدور المناسب لحسابك."
        />
      </Card>
    );
  }

  return <Outlet />;
}
