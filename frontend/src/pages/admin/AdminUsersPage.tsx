import { useState } from 'react';
import toast from 'react-hot-toast';
import { useNavigate } from 'react-router-dom';
import { Search, UserX, UserCheck } from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Input, Select } from '../../components/ui/Input';
import { Table, type Column } from '../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, Spinner, ConfirmDialog } from '../../components/ui/Feedback';
import { useAdminUsers, useSetUserActiveStatus } from '../../hooks/useAdmin';
import { useStaffAccess } from '../../hooks/useStaffAccess';
import { P } from '../../lib/permissions';
import { getErrorMessage } from '../../lib/api';
import { formatDate } from '../../lib/utils';
import type { AdminUserListItem } from '../../lib/types';

/**
 * Platform-wide user management - every account regardless of which
 * groups they belong to. Restricted server-side to SuperAdmin/Admin. A
 * suspended (IsActive=false) account can still exist in every group it
 * was already a member of; this only blocks them from signing in again
 * (enforced in AuthController, not here) - it isn't the same as removing
 * them from a group.
 */
export default function AdminUsersPage() {
  const navigate = useNavigate();
  const [pageNumber, setPageNumber] = useState(1);
  const [search, setSearch] = useState('');
  const [isActive, setIsActive] = useState<'' | 'true' | 'false'>('');
  const [statusTarget, setStatusTarget] = useState<AdminUserListItem | null>(null);

  const { data, isLoading, isError, error, refetch } = useAdminUsers({
    pageNumber,
    pageSize: 20,
    search: search || undefined,
    isActive: isActive === '' ? undefined : isActive === 'true',
  });

  const setStatus = useSetUserActiveStatus();
  const canManageUsers = useStaffAccess().can(P.UsersManage);

  function handleToggleStatus() {
    if (!statusTarget) return;
    setStatus.mutate(
      { userId: statusTarget.id, isActive: !statusTarget.isActive },
      {
        onSuccess: () => {
          toast.success(statusTarget.isActive ? 'تم تعطيل الحساب' : 'تم تفعيل الحساب');
          setStatusTarget(null);
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  const columns: Column<AdminUserListItem>[] = [
    {
      header: 'المستخدم',
      cell: (u) => (
        <div>
          <p className="font-medium text-nile-950 dark:text-sand-50">{u.fullName}</p>
          <p className="text-xs text-nile-700/50 dark:text-sand-200/50">{u.email}</p>
        </div>
      ),
    },
    { header: 'الهاتف', cell: (u) => u.phoneNumber ?? '—' },
    {
      header: 'الأدوار',
      cell: (u) => (
        <div className="flex flex-wrap gap-1">
          {u.roles.length === 0 ? (
            <span className="text-xs text-nile-700/40 dark:text-sand-200/40">—</span>
          ) : (
            u.roles.map((r) => (
              <Badge key={r} tone="neutral" dot={false}>
                {r}
              </Badge>
            ))
          )}
        </div>
      ),
    },
    { header: 'عدد الجمعيات', cell: (u) => u.groupsCount },
    {
      header: 'الحالة',
      cell: (u) => (u.isActive ? <Badge tone="success">نشط</Badge> : <Badge tone="danger">معطّل</Badge>),
    },
    { header: 'تاريخ التسجيل', cell: (u) => formatDate(u.createdAt) },
    {
      header: '',
      cell: (u) => !canManageUsers ? null : (
        <Button
          size="sm"
          variant={u.isActive ? 'outline' : 'primary'}
          icon={u.isActive ? <UserX className="size-3.5" /> : <UserCheck className="size-3.5" />}
          onClick={(e) => {
            e.stopPropagation();
            setStatusTarget(u);
          }}
        >
          {u.isActive ? 'تعطيل' : 'تفعيل'}
        </Button>
      ),
    },
  ];

  return (
    <div className="space-y-5">
      <div>
        <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">إدارة المستخدمين</h2>
        <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">كل حسابات المنصة، بغض النظر عن عضويتهم في أي جمعية</p>
      </div>

      <Card className="p-4">
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
          <Input
            className="sm:col-span-2"
            icon={<Search className="size-4" />}
            placeholder="بحث بالاسم أو البريد أو رقم الهاتف"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPageNumber(1);
            }}
          />
          <Select
            placeholder="كل الحالات"
            value={isActive}
            onChange={(e) => {
              setIsActive(e.target.value as '' | 'true' | 'false');
              setPageNumber(1);
            }}
          >
            <option value="true">نشط فقط</option>
            <option value="false">معطّل فقط</option>
          </Select>
        </div>
      </Card>

      <Card>
        {isLoading ? (
          <Spinner />
        ) : isError ? (
          <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState title="مفيش مستخدمين مطابقين" />
        ) : (
          <>
            <Table
              columns={columns}
              rows={data.items}
              keyExtractor={(u) => u.id}
              onRowClick={(u) => navigate(`/admin/users/${u.id}`)}
            />
            <Pagination
              pageNumber={data.pageNumber}
              totalPages={data.totalPages}
              totalCount={data.totalCount}
              pageSize={data.pageSize}
              onPageChange={setPageNumber}
            />
          </>
        )}
      </Card>

      <ConfirmDialog
        open={!!statusTarget}
        onClose={() => setStatusTarget(null)}
        onConfirm={handleToggleStatus}
        title={statusTarget?.isActive ? 'تعطيل الحساب' : 'تفعيل الحساب'}
        description={
          statusTarget?.isActive
            ? `متأكد إنك عايز تعطّل حساب "${statusTarget.fullName}"؟ لن يقدر يسجّل الدخول بعد كده.`
            : `متأكد إنك عايز تفعّل حساب "${statusTarget?.fullName}"؟`
        }
        danger={statusTarget?.isActive}
        confirmLabel={statusTarget?.isActive ? 'تعطيل' : 'تفعيل'}
        loading={setStatus.isPending}
      />
    </div>
  );
}
