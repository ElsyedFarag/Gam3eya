import { useState } from 'react';
import toast from 'react-hot-toast';
import { useNavigate, useParams } from 'react-router-dom';
import { ArrowRight, Mail, Phone, ShieldCheck, UserCheck, UserX } from 'lucide-react';
import { Badge, Card, CardHeader } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { ErrorState, Spinner, ConfirmDialog } from '../../components/ui/Feedback';
import { useAdminUserDetail, useSetUserActiveStatus } from '../../hooks/useAdmin';
import { getErrorMessage } from '../../lib/api';
import { formatDate, formatDateTime } from '../../lib/utils';

export default function AdminUserDetailPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const { data: user, isLoading, isError, error, refetch } = useAdminUserDetail(id);
  const setStatus = useSetUserActiveStatus();
  const [confirmOpen, setConfirmOpen] = useState(false);

  if (isLoading) return <Spinner />;
  if (isError) return <ErrorState message={getErrorMessage(error)} onRetry={refetch} />;
  if (!user) return null;

  function handleToggleStatus() {
    if (!user) return;
    setStatus.mutate(
      { userId: user.id, isActive: !user.isActive },
      {
        onSuccess: () => {
          toast.success(user.isActive ? 'تم تعطيل الحساب' : 'تم تفعيل الحساب');
          setConfirmOpen(false);
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <div className="space-y-5">
      <button
        onClick={() => navigate('/admin/users')}
        className="flex items-center gap-1.5 text-sm font-medium text-nile-700/70 dark:text-sand-200/70 hover:text-nile-950 dark:hover:text-sand-50"
      >
        <ArrowRight className="size-4" />
        رجوع لقائمة المستخدمين
      </button>

      <Card className="p-5">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div>
            <div className="flex items-center gap-2.5">
              <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">{user.fullName}</h2>
              {user.isActive ? <Badge tone="success">نشط</Badge> : <Badge tone="danger">معطّل</Badge>}
            </div>
            <div className="mt-2 space-y-1 text-sm text-nile-700/70 dark:text-sand-200/70">
              <p className="flex items-center gap-2">
                <Mail className="size-3.5" /> {user.email}
                {user.emailConfirmed ? (
                  <Badge tone="success" dot={false} className="text-[10px]">
                    موثّق
                  </Badge>
                ) : (
                  <Badge tone="warning" dot={false} className="text-[10px]">
                    غير موثّق
                  </Badge>
                )}
              </p>
              {user.phoneNumber && (
                <p className="flex items-center gap-2">
                  <Phone className="size-3.5" /> {user.phoneNumber}
                  {user.phoneNumberConfirmed ? (
                    <Badge tone="success" dot={false} className="text-[10px]">
                      موثّق
                    </Badge>
                  ) : (
                    <Badge tone="warning" dot={false} className="text-[10px]">
                      غير موثّق
                    </Badge>
                  )}
                </p>
              )}
              <p className="flex items-center gap-2">
                <ShieldCheck className="size-3.5" />
                التحقق بخطوتين: {user.twoFactorEnabled ? 'مفعّل' : 'غير مفعّل'}
              </p>
            </div>
            <div className="mt-3 flex flex-wrap gap-1.5">
              {user.roles.map((r) => (
                <Badge key={r} tone="neutral" dot={false}>
                  {r}
                </Badge>
              ))}
            </div>
          </div>
          <Button
            variant={user.isActive ? 'danger' : 'primary'}
            icon={user.isActive ? <UserX className="size-4" /> : <UserCheck className="size-4" />}
            onClick={() => setConfirmOpen(true)}
          >
            {user.isActive ? 'تعطيل الحساب' : 'تفعيل الحساب'}
          </Button>
        </div>

        <div className="mt-4 grid grid-cols-2 gap-4 border-t border-nile-100 dark:border-nile-800 pt-4 text-sm sm:grid-cols-2">
          <div>
            <p className="text-nile-700/50 dark:text-sand-200/50">تاريخ التسجيل</p>
            <p className="font-medium text-nile-950 dark:text-sand-50">{formatDate(user.createdAt)}</p>
          </div>
          <div>
            <p className="text-nile-700/50 dark:text-sand-200/50">آخر تسجيل دخول</p>
            <p className="font-medium text-nile-950 dark:text-sand-50">
              {user.lastLoginAt ? formatDateTime(user.lastLoginAt) : 'لم يسجل الدخول بعد'}
            </p>
          </div>
        </div>
      </Card>

      <Card>
        <CardHeader title="عضويات الجمعيات" subtitle={`عضو في ${user.groups.length} جمعية`} />
        {user.groups.length === 0 ? (
          <p className="p-5 text-sm text-nile-700/50 dark:text-sand-200/50">هذا المستخدم مش عضو في أي جمعية.</p>
        ) : (
          <ul className="divide-y divide-nile-50 dark:divide-nile-800">
            {user.groups.map((g) => (
              <li key={g.groupId} className="flex items-center justify-between gap-3 px-5 py-3">
                <button
                  onClick={() => navigate(`/groups/${g.groupId}`)}
                  className="min-w-0 truncate text-sm font-medium text-nile-950 dark:text-sand-50 hover:underline"
                >
                  {g.groupName}
                </button>
                <div className="flex shrink-0 items-center gap-2">
                  <Badge tone="neutral" dot={false}>
                    {g.role}
                  </Badge>
                  <Badge tone="neutral" dot={false}>
                    {g.status}
                  </Badge>
                </div>
              </li>
            ))}
          </ul>
        )}
      </Card>

      <ConfirmDialog
        open={confirmOpen}
        onClose={() => setConfirmOpen(false)}
        onConfirm={handleToggleStatus}
        title={user.isActive ? 'تعطيل الحساب' : 'تفعيل الحساب'}
        description={
          user.isActive
            ? `متأكد إنك عايز تعطّل حساب "${user.fullName}"؟ لن يقدر يسجّل الدخول بعد كده.`
            : `متأكد إنك عايز تفعّل حساب "${user.fullName}"؟`
        }
        danger={user.isActive}
        confirmLabel={user.isActive ? 'تعطيل' : 'تفعيل'}
        loading={setStatus.isPending}
      />
    </div>
  );
}
