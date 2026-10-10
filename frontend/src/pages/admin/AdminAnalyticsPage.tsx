import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Legend,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { BarChart3 } from 'lucide-react';
import { Badge, Card, CardHeader } from '../../components/ui/Card';
import { Select } from '../../components/ui/Input';
import { Table, type Column } from '../../components/ui/Table';
import { EmptyState, ErrorState, Spinner } from '../../components/ui/Feedback';
import { useAdminAnalytics } from '../../hooks/useAdmin';
import { getErrorMessage } from '../../lib/api';
import { formatCurrency, formatNumber } from '../../lib/utils';
import type { AdminGroupPerformance } from '../../lib/types';

const pct = (v: number) => `${(v * 100).toFixed(1)}%`;

function Kpi({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <Card className="p-4">
      <p className="text-xs font-medium text-nile-700/70 dark:text-sand-200/70">{label}</p>
      <p className="mt-1 font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50">{value}</p>
      {hint && <p className="mt-1 text-xs text-nile-700/60 dark:text-sand-200/60">{hint}</p>}
    </Card>
  );
}

function ChartBox({ children }: { children: React.ReactElement }) {
  // dir=ltr: recharts lays out axes left-to-right regardless of page direction.
  return (
    <div className="h-64 w-full p-3" dir="ltr">
      <ResponsiveContainer width="100%" height="100%">
        {children}
      </ResponsiveContainer>
    </div>
  );
}

const axisTick = { fontSize: 11, fill: '#146356' };

export default function AdminAnalyticsPage() {
  const [months, setMonths] = useState(12);
  const { data, isLoading, isError, error, refetch } = useAdminAnalytics(months);

  const growthRows = useMemo(
    () => (data?.growth ?? []).map((g) => ({ month: g.month, مستخدمين: g.newUsers, جمعيات: g.newGroups })),
    [data],
  );

  const churnRows = useMemo(
    () =>
      (data?.churn ?? []).map((c) => ({
        month: c.month,
        churn: Number((c.churnRate * 100).toFixed(2)),
      })),
    [data],
  );

  // One series per currency - amounts in different currencies are never added together.
  const currencies = useMemo(
    () => Array.from(new Set((data?.growth ?? []).flatMap((g) => g.collected.map((c) => c.currency)))).sort(),
    [data],
  );
  const collectedRows = useMemo(
    () =>
      (data?.growth ?? []).map((g) => ({
        month: g.month,
        ...Object.fromEntries(currencies.map((cur) => [cur, g.collected.find((c) => c.currency === cur)?.amount ?? 0])),
      })),
    [data, currencies],
  );

  const totals = useMemo(() => {
    const growth = data?.growth ?? [];
    const churn = data?.churn ?? [];
    const lastChurn = churn[churn.length - 1];
    return {
      newUsers: growth.reduce((s, g) => s + g.newUsers, 0),
      newGroups: growth.reduce((s, g) => s + g.newGroups, 0),
      lastChurn,
    };
  }, [data]);

  const columns: Column<AdminGroupPerformance>[] = [
    {
      header: 'الجمعية',
      cell: (g) => (
        <div>
          <p className="font-semibold">{g.name}</p>
          <p className="text-xs text-nile-700/70 dark:text-sand-200/70">
            {g.status} · {formatNumber(g.activeMembers)} عضو
          </p>
        </div>
      ),
    },
    { header: 'المستحق حتى الآن', cell: (g) => formatCurrency(g.dueSoFar, g.currency) },
    { header: 'المحصّل', cell: (g) => formatCurrency(g.collected, g.currency) },
    {
      header: 'المتأخر',
      cell: (g) =>
        g.overdue > 0 ? (
          <span className="font-semibold text-danger-600">{formatCurrency(g.overdue, g.currency)}</span>
        ) : (
          '—'
        ),
    },
    {
      header: 'نسبة التحصيل',
      cell: (g) => {
        const tone = g.collectionRate >= 0.9 ? 'success' : g.collectionRate >= 0.7 ? 'warning' : 'danger';
        return <Badge tone={tone}>{pct(g.collectionRate)}</Badge>;
      },
    },
  ];

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">التقارير والتحليلات</h2>
          <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">
            نمو المنصة، فقدان المشتركين، وأداء تحصيل كل جمعية
          </p>
        </div>
        <div className="w-40">
          <Select value={String(months)} onChange={(e) => setMonths(Number(e.target.value))} aria-label="الفترة">
            <option value="6">آخر 6 شهور</option>
            <option value="12">آخر 12 شهر</option>
            <option value="24">آخر 24 شهر</option>
          </Select>
        </div>
      </div>

      {isLoading ? (
        <Spinner />
      ) : isError ? (
        <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
      ) : !data ? null : (
        <>
          <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
            <Kpi label="مستخدمين جدد" value={formatNumber(totals.newUsers)} hint={`خلال ${months} شهر`} />
            <Kpi label="جمعيات جديدة" value={formatNumber(totals.newGroups)} hint={`خلال ${months} شهر`} />
            <Kpi
              label="فقدان المشتركين (الشهر الحالي)"
              value={totals.lastChurn ? pct(totals.lastChurn.churnRate) : '—'}
              hint={
                totals.lastChurn
                  ? `${totals.lastChurn.canceled} إلغاء + ${totals.lastChurn.expired} انتهاء من ${totals.lastChurn.activeAtStart}`
                  : undefined
              }
            />
            {data.collectionByCurrency.length === 0 ? (
              <Kpi label="نسبة التحصيل" value="—" hint="لا توجد أقساط مستحقة بعد" />
            ) : (
              data.collectionByCurrency.map((c) => (
                <Kpi
                  key={c.currency}
                  label={`نسبة التحصيل (${c.currency})`}
                  value={pct(c.collectionRate)}
                  hint={`متأخر ${formatCurrency(c.overdue, c.currency)}`}
                />
              ))
            )}
          </div>

          <div className="grid grid-cols-1 gap-5 lg:grid-cols-2">
            <Card>
              <CardHeader title="النمو الشهري" subtitle="مستخدمين وجمعيات جديدة" />
              <ChartBox>
                <BarChart data={growthRows} margin={{ top: 8, right: 8, bottom: 0, left: -16 }}>
                  <CartesianGrid vertical={false} stroke="#e9e2d0" />
                  <XAxis dataKey="month" tick={axisTick} axisLine={false} tickLine={false} />
                  <YAxis allowDecimals={false} tick={axisTick} axisLine={false} tickLine={false} />
                  <Tooltip />
                  <Legend />
                  <Bar dataKey="مستخدمين" fill="#146356" radius={[4, 4, 0, 0]} />
                  <Bar dataKey="جمعيات" fill="#d9a441" radius={[4, 4, 0, 0]} />
                </BarChart>
              </ChartBox>
            </Card>

            <Card>
              <CardHeader title="فقدان المشتركين المدفوعين" subtitle="(إلغاء + انتهاء بدون تجديد) ÷ المشتركين في بداية الشهر" />
              <ChartBox>
                <LineChart data={churnRows} margin={{ top: 8, right: 8, bottom: 0, left: -16 }}>
                  <CartesianGrid vertical={false} stroke="#e9e2d0" />
                  <XAxis dataKey="month" tick={axisTick} axisLine={false} tickLine={false} />
                  <YAxis unit="%" tick={axisTick} axisLine={false} tickLine={false} />
                  <Tooltip formatter={(v) => `${v}%`} />
                  <Line type="monotone" dataKey="churn" name="Churn" stroke="#c0392b" strokeWidth={2} dot />
                </LineChart>
              </ChartBox>
            </Card>

            <Card className="lg:col-span-2">
              <CardHeader title="المبالغ المحصّلة شهريًا" subtitle="لكل عملة على حدة - لا يتم الجمع بين عملات مختلفة" />
              {currencies.length === 0 ? (
                <p className="p-5 text-sm text-nile-700/70 dark:text-sand-200/70">لا توجد مدفوعات في هذه الفترة.</p>
              ) : (
                <ChartBox>
                  <BarChart data={collectedRows} margin={{ top: 8, right: 8, bottom: 0, left: 8 }}>
                    <CartesianGrid vertical={false} stroke="#e9e2d0" />
                    <XAxis dataKey="month" tick={axisTick} axisLine={false} tickLine={false} />
                    <YAxis tickFormatter={(v) => formatNumber(v)} tick={axisTick} axisLine={false} tickLine={false} />
                    <Tooltip formatter={(v) => formatNumber(Number(v))} />
                    <Legend />
                    {currencies.map((cur, i) => (
                      <Bar key={cur} dataKey={cur} fill={['#146356', '#d9a441', '#2563eb', '#7c3aed'][i % 4]} radius={[4, 4, 0, 0]} />
                    ))}
                  </BarChart>
                </ChartBox>
              )}
            </Card>
          </div>

          <Card>
            <CardHeader
              title="أداء التحصيل لكل جمعية"
              subtitle="الأسوأ أولًا - يحسب الأقساط المستحقة حتى اليوم فقط (وليس القادمة)"
            />
            {data.groupPerformance.length === 0 ? (
              <EmptyState icon={<BarChart3 className="size-6 text-nile-500" />} title="لا توجد أقساط مستحقة بعد" />
            ) : (
              <>
                <Table columns={columns} rows={data.groupPerformance} keyExtractor={(g) => g.groupId} />
                <p className="p-3 text-xs text-nile-700/60 dark:text-sand-200/60">
                  اضغط لمراجعة جمعية في{' '}
                  <Link to="/admin/groups" className="underline">
                    كل الجمعيات
                  </Link>
                  . يُعرض أسوأ {data.groupPerformance.length} فقط.
                </p>
              </>
            )}
          </Card>
        </>
      )}
    </div>
  );
}
