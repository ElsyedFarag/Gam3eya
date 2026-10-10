import { Link } from 'react-router-dom';
import {
  AlertCircle,
  ArrowLeft,
  CalendarClock,
  Coins,
  TrendingDown,
  TrendingUp,
  Users2,
  Wallet,
} from 'lucide-react';
import { Bar, BarChart, CartesianGrid, Cell, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { useDashboard } from '../hooks/useDashboard';
import { Card, CardHeader } from '../components/ui/Card';
import { CardSkeleton, ErrorState } from '../components/ui/Feedback';
import { formatCurrency, formatNumber } from '../lib/utils';
import { getErrorMessage } from '../lib/api';
import { useAuthStore } from '../store/authStore';
import type { CurrencyDashboardTotals } from '../lib/types';

function StatCard({
  label,
  value,
  icon: Icon,
  tone,
  hint,
  to,
}: {
  label: string;
  value: string;
  icon: React.ComponentType<{ className?: string }>;
  tone: 'nile' | 'gold' | 'success' | 'danger';
  hint?: string;
  to?: string;
}) {
  const toneClasses = {
    nile: 'bg-nile-900 text-white',
    gold: 'bg-gold-600 text-white',
    success: 'bg-success-100 text-success-600 dark:bg-success-600/20 dark:text-success-100',
    danger: 'bg-danger-100 text-danger-600 dark:bg-danger-600/20 dark:text-danger-100',
  }[tone];

  const content = (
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
  );

  if (to) {
    return (
      <Card className="p-5 transition-shadow hover:shadow-md hover:shadow-nile-900/[0.06]">
        <Link to={to} className="block outline-none focus-visible:ring-2 focus-visible:ring-nile-500/40 rounded-lg">
          {content}
        </Link>
      </Card>
    );
  }

  return <Card className="p-5">{content}</Card>;
}

const MONEY_CHART_COLORS = ['#2f8f5b', '#c1443a', '#2c6fa8'];

// Renders one chart per currency rather than one combined chart - the
// numbers behind each bar can come from groups in different currencies
// (see CurrencyDashboardTotals), so mixing them into a single chart would
// visually compare amounts that aren't actually comparable.
function MoneyOverviewChart({
  currency,
  totalCollected,
  totalOutstanding,
  totalPayouts,
}: {
  currency: string;
  totalCollected: number;
  totalOutstanding: number;
  totalPayouts: number;
}) {
  const data = [
    { name: 'المحصّل', value: totalCollected },
    { name: 'المستحق', value: totalOutstanding },
    { name: 'المدفوعات', value: totalPayouts },
  ];

  const allZero = data.every((d) => d.value === 0);

  return (
    <Card>
      <CardHeader
        title={`نظرة مالية عامة (${currency})`}
        subtitle="مقارنة بين المحصّل والمستحق والمدفوعات"
      />
      <div className="p-5">
        {allZero ? (
          <p className="py-10 text-center text-sm text-nile-700/50 dark:text-sand-200/50">لا توجد بيانات مالية كفاية للعرض بعد.</p>
        ) : (
          <div className="h-64 w-full" dir="ltr">
            <ResponsiveContainer width="100%" height="100%">
              <BarChart data={data} layout="vertical" margin={{ top: 4, right: 16, bottom: 4, left: 4 }}>
                <CartesianGrid horizontal={false} stroke="#e9e2d0" />
                <XAxis
                  type="number"
                  tickFormatter={(v) => formatNumber(v)}
                  tick={{ fontSize: 12, fill: '#146356' }}
                  axisLine={false}
                  tickLine={false}
                />
                <YAxis
                  type="category"
                  dataKey="name"
                  tick={{ fontSize: 13, fill: '#08211d', fontWeight: 600 }}
                  axisLine={false}
                  tickLine={false}
                  width={90}
                />
                <Tooltip
                  cursor={{ fill: '#f1f9f6' }}
                  formatter={(value) => formatCurrency(Number(value), currency)}
                  contentStyle={{ borderRadius: 12, border: '1px solid #dcf0ea', fontSize: 13 }}
                />
                <Bar dataKey="value" radius={[0, 8, 8, 0]} maxBarSize={36}>
                  {data.map((entry, i) => (
                    <Cell key={entry.name} fill={MONEY_CHART_COLORS[i]} />
                  ))}
                </Bar>
              </BarChart>
            </ResponsiveContainer>
          </div>
        )}
      </div>
    </Card>
  );
}

function MoneySummaryCards({ currency, totalCollected, totalOutstanding, totalPayouts }: CurrencyDashboardTotals) {
  return (
    <div className="grid grid-cols-1 gap-4 sm:grid-cols-3 lg:grid-cols-1">
      <Card className="p-5">
        <div className="flex items-center gap-3">
          <div className="flex size-11 items-center justify-center rounded-xl bg-success-100 text-success-600 dark:bg-success-600/20 dark:text-success-100">
            <TrendingUp className="size-5" />
          </div>
          <p className="text-sm text-nile-700/60 dark:text-sand-200/60">إجمالي المحصّل ({currency})</p>
        </div>
        <p className="mt-4 font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50">
          {formatCurrency(totalCollected, currency)}
        </p>
      </Card>
      <Card className="p-5">
        <div className="flex items-center gap-3">
          <div className="flex size-11 items-center justify-center rounded-xl bg-warning-100 text-warning-600 dark:bg-warning-600/20 dark:text-warning-100">
            <TrendingDown className="size-5" />
          </div>
          <p className="text-sm text-nile-700/60 dark:text-sand-200/60">إجمالي المستحق ({currency})</p>
        </div>
        <p className="mt-4 font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50">
          {formatCurrency(totalOutstanding, currency)}
        </p>
      </Card>
      <Card className="p-5">
        <div className="flex items-center gap-3">
          <div className="flex size-11 items-center justify-center rounded-xl bg-info-100 text-info-600 dark:bg-info-600/20 dark:text-info-100">
            <Wallet className="size-5" />
          </div>
          <p className="text-sm text-nile-700/60 dark:text-sand-200/60">إجمالي المدفوعات ({currency})</p>
        </div>
        <p className="mt-4 font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50">
          {formatCurrency(totalPayouts, currency)}
        </p>
      </Card>
    </div>
  );
}

export default function DashboardPage() {
  const { data, isLoading, isError, error, refetch } = useDashboard();
  const user = useAuthStore((s) => s.user);
  const isGlobalAdmin = useAuthStore((s) => s.isGlobalAdmin());

  if (isLoading) {
    return (
      <div className="space-y-6">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <div className="h-6 w-48 animate-pulse rounded-full bg-nile-100 dark:bg-nile-800" />
            <div className="mt-2 h-4 w-64 animate-pulse rounded-full bg-nile-50 dark:bg-nile-800" />
          </div>
        </div>
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {Array.from({ length: 4 }).map((_, i) => (
            <CardSkeleton key={i} />
          ))}
        </div>
      </div>
    );
  }
  if (isError) return <ErrorState message={getErrorMessage(error)} onRetry={refetch} />;
  if (!data) return null;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">
            أهلاً بيك يا {user?.firstName} 👋
          </h2>
          <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">
            {isGlobalAdmin ? 'نظرة عامة على كل الجمعيات في المنصة' : 'نظرة عامة على جمعياتك النشطة'}
          </p>
        </div>
        <Link
          to="/groups"
          className="inline-flex items-center gap-1.5 rounded-xl bg-nile-800 px-4 py-2.5 text-sm font-medium text-white hover:bg-nile-900"
        >
          إدارة الجمعيات
          <ArrowLeft className="size-4" />
        </Link>
      </div>

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <StatCard
          label="عدد الجمعيات"
          value={formatNumber(data.groupsCount)}
          icon={Coins}
          tone="nile"
          hint={`${formatNumber(data.activeGroupsCount)} نشطة حاليًا`}
          to="/groups"
        />
        <StatCard label="إجمالي الأعضاء" value={formatNumber(data.membersCount)} icon={Users2} tone="gold" />
        <StatCard
          label="أقساط متأخرة"
          value={formatNumber(data.overdueInstallments)}
          icon={AlertCircle}
          tone="danger"
          to="/installments/overdue"
        />
        <StatCard
          label="أقساط قادمة"
          value={formatNumber(data.upcomingInstallments)}
          icon={CalendarClock}
          tone="success"
          to="/installments/upcoming"
        />
      </div>

      {data.totals.length === 0 ? (
        <Card className="p-8 text-center text-sm text-nile-700/50 dark:text-sand-200/50">لا توجد بيانات مالية كفاية للعرض بعد.</Card>
      ) : (
        data.totals.map((currencyTotals) => (
          <div key={currencyTotals.currency} className="grid grid-cols-1 gap-4 lg:grid-cols-3">
            <div className="lg:col-span-2">
              <MoneyOverviewChart
                currency={currencyTotals.currency}
                totalCollected={currencyTotals.totalCollected}
                totalOutstanding={currencyTotals.totalOutstanding}
                totalPayouts={currencyTotals.totalPayouts}
              />
            </div>
            <MoneySummaryCards {...currencyTotals} />
          </div>
        ))
      )}

      <Card>
        <CardHeader
          title="روابط سريعة"
          subtitle="أهم الحاجات اللي ممكن تحتاجها دلوقتي"
        />
        <div className="grid grid-cols-1 gap-3 p-5 sm:grid-cols-3">
          <Link
            to="/installments/overdue"
            className="flex items-center gap-3 rounded-xl border border-nile-100 dark:border-nile-800 p-4 hover:border-nile-300 hover:bg-nile-50/50 dark:hover:border-nile-600 dark:hover:bg-nile-800/50"
          >
            <AlertCircle className="size-5 text-danger-600" />
            <div>
              <p className="text-sm font-semibold text-nile-950 dark:text-sand-50">الأقساط المتأخرة</p>
              <p className="text-xs text-nile-700/50 dark:text-sand-200/50">راجع الأعضاء المتأخرين في السداد</p>
            </div>
          </Link>
          <Link
            to="/installments/upcoming"
            className="flex items-center gap-3 rounded-xl border border-nile-100 dark:border-nile-800 p-4 hover:border-nile-300 hover:bg-nile-50/50 dark:hover:border-nile-600 dark:hover:bg-nile-800/50"
          >
            <CalendarClock className="size-5 text-nile-700 dark:text-sand-200" />
            <div>
              <p className="text-sm font-semibold text-nile-950 dark:text-sand-50">الأقساط القادمة</p>
              <p className="text-xs text-nile-700/50 dark:text-sand-200/50">استعد لمواعيد التحصيل الجاية</p>
            </div>
          </Link>
          <Link
            to="/invitations"
            className="flex items-center gap-3 rounded-xl border border-nile-100 dark:border-nile-800 p-4 hover:border-nile-300 hover:bg-nile-50/50 dark:hover:border-nile-600 dark:hover:bg-nile-800/50"
          >
            <Users2 className="size-5 text-gold-600" />
            <div>
              <p className="text-sm font-semibold text-nile-950 dark:text-sand-50">دعواتي</p>
              <p className="text-xs text-nile-700/50 dark:text-sand-200/50">دعوات الانضمام لجمعيات جديدة</p>
            </div>
          </Link>
        </div>
      </Card>
    </div>
  );
}
