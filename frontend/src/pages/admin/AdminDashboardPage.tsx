import { Link } from 'react-router-dom';
import { AlertOctagon, CheckCircle2, Coins, PauseCircle, UserPlus, Users2, Wallet } from 'lucide-react';
import { Card, CardHeader } from '../../components/ui/Card';
import { CardSkeleton, ErrorState } from '../../components/ui/Feedback';
import { useAdminDashboard } from '../../hooks/useAdmin';
import { getErrorMessage } from '../../lib/api';
import { formatCurrency, formatNumber } from '../../lib/utils';

function StatCard({
  label,
  value,
  icon: Icon,
  tone,
  hint,
}: {
  label: string;
  value: string;
  icon: React.ComponentType<{ className?: string }>;
  tone: 'nile' | 'gold' | 'success' | 'danger' | 'warning';
  hint?: string;
}) {
  const toneClasses = {
    nile: 'bg-nile-900 text-white',
    gold: 'bg-gold-600 text-white',
    success: 'bg-success-100 text-success-600 dark:bg-success-600/20 dark:text-success-100',
    danger: 'bg-danger-100 text-danger-600 dark:bg-danger-600/20 dark:text-danger-100',
    warning: 'bg-warning-100 text-warning-600 dark:bg-warning-600/20 dark:text-warning-100',
  }[tone];

  return (
    <Card className="p-5">
      <div className="flex items-start justify-between">
        <div>
          <p className="text-sm text-nile-700/60 dark:text-sand-200/60">{label}</p>
          <p className="mt-2 font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50">{value}</p>
          {hint && <p className="mt-1 text-xs text-nile-700/50 dark:text-sand-200/50">{hint}</p>}
        </div>
        <div className={`flex size-11 shrink-0 items-center justify-center rounded-xl ${toneClasses}`}>
          <Icon className="size-5" />
        </div>
      </div>
    </Card>
  );
}

/**
 * The platform-wide back-office landing page - restricted server-side to
 * SuperAdmin/Admin (see AdminController). Shown as a distinct section
 * from the regular member-facing dashboard (DashboardPage), since a
 * global admin needs aggregate numbers across every user/group in the
 * system, not "my groups".
 */
export default function AdminDashboardPage() {
  const { data, isLoading, isError, error, refetch } = useAdminDashboard();

  if (isLoading) {
    return (
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        {Array.from({ length: 8 }).map((_, i) => (
          <CardSkeleton key={i} />
        ))}
      </div>
    );
  }

  if (isError) return <ErrorState message={getErrorMessage(error)} onRetry={refetch} />;
  if (!data) return null;

  return (
    <div className="space-y-6">
      <div>
        <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">لوحة تحكم الإدارة</h2>
        <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">نظرة شاملة على كل المستخدمين والجمعيات على المنصة</p>
      </div>

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <StatCard
          label="إجمالي المستخدمين"
          value={formatNumber(data.totalUsers)}
          icon={Users2}
          tone="nile"
          hint={`${formatNumber(data.activeUsers)} نشط، ${formatNumber(data.inactiveUsers)} معطّل`}
        />
        <StatCard
          label="مستخدمون جدد (٧ أيام)"
          value={formatNumber(data.newUsersLast7Days)}
          icon={UserPlus}
          tone="gold"
        />
        <StatCard label="إجمالي الجمعيات" value={formatNumber(data.totalGroups)} icon={Coins} tone="nile" />
        <StatCard label="إجمالي الأعضاء النشطين" value={formatNumber(data.totalMembers)} icon={Users2} tone="success" />
        <StatCard
          label="جمعيات نشطة"
          value={formatNumber(data.activeGroups)}
          icon={CheckCircle2}
          tone="success"
        />
        <StatCard
          label="جمعيات متوقفة مؤقتًا"
          value={formatNumber(data.pausedGroups)}
          icon={PauseCircle}
          tone="warning"
        />
        <StatCard
          label="جمعيات مكتملة"
          value={formatNumber(data.completedGroups)}
          icon={CheckCircle2}
          tone="nile"
        />
        <StatCard
          label="جمعيات ملغاة"
          value={formatNumber(data.cancelledGroups)}
          icon={AlertOctagon}
          tone="danger"
        />
      </div>

      <Card>
        <CardHeader title="الأرصدة المالية حسب العملة" subtitle="مجمّعة عبر كل الجمعيات على المنصة" />
        {data.totals.length === 0 ? (
          <p className="p-8 text-center text-sm text-nile-700/50 dark:text-sand-200/50">لا توجد بيانات مالية كفاية للعرض بعد.</p>
        ) : (
          <div className="grid grid-cols-1 gap-4 p-5 sm:grid-cols-2 lg:grid-cols-3">
            {data.totals.map((t) => (
              <div key={t.currency} className="rounded-xl border border-nile-100 dark:border-nile-800 p-4">
                <p className="mb-3 text-sm font-bold text-nile-900 dark:text-sand-100">{t.currency}</p>
                <div className="space-y-2 text-sm">
                  <div className="flex items-center justify-between">
                    <span className="text-nile-700/60 dark:text-sand-200/60">إجمالي المحصّل</span>
                    <span className="font-medium text-nile-950 dark:text-sand-50">{formatCurrency(t.totalCollected, t.currency)}</span>
                  </div>
                  <div className="flex items-center justify-between">
                    <span className="text-nile-700/60 dark:text-sand-200/60">إجمالي المستحق</span>
                    <span className="font-medium text-nile-950 dark:text-sand-50">{formatCurrency(t.totalOutstanding, t.currency)}</span>
                  </div>
                  <div className="flex items-center justify-between">
                    <span className="text-nile-700/60 dark:text-sand-200/60">إجمالي المدفوعات</span>
                    <span className="font-medium text-nile-950 dark:text-sand-50">{formatCurrency(t.totalPayouts, t.currency)}</span>
                  </div>
                </div>
              </div>
            ))}
          </div>
        )}
      </Card>

      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <Link
          to="/admin/users"
          className="flex items-center gap-3 rounded-xl border border-nile-100 dark:border-nile-800 bg-white dark:bg-nile-900 p-4 hover:border-nile-300 hover:bg-nile-50/50 dark:hover:border-nile-600 dark:hover:bg-nile-800/50"
        >
          <Users2 className="size-5 text-nile-700 dark:text-sand-200" />
          <div>
            <p className="text-sm font-semibold text-nile-950 dark:text-sand-50">إدارة المستخدمين</p>
            <p className="text-xs text-nile-700/50 dark:text-sand-200/50">بحث، تفعيل/تعطيل الحسابات</p>
          </div>
        </Link>
        <Link
          to="/admin/groups"
          className="flex items-center gap-3 rounded-xl border border-nile-100 dark:border-nile-800 bg-white dark:bg-nile-900 p-4 hover:border-nile-300 hover:bg-nile-50/50 dark:hover:border-nile-600 dark:hover:bg-nile-800/50"
        >
          <Wallet className="size-5 text-gold-600" />
          <div>
            <p className="text-sm font-semibold text-nile-950 dark:text-sand-50">كل الجمعيات</p>
            <p className="text-xs text-nile-700/50 dark:text-sand-200/50">استعراض كل جمعية على المنصة بغض النظر عن العضوية</p>
          </div>
        </Link>
      </div>
    </div>
  );
}
