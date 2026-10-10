import { Users2, TrendingUp, CalendarCheck2, PieChart } from 'lucide-react';
import { useGroupSummaryReport } from '../../../hooks/useReports';
import { Spinner, ErrorState } from '../../../components/ui/Feedback';
import { getErrorMessage } from '../../../lib/api';
import { formatCurrency, formatNumber } from '../../../lib/utils';
import type { GroupResponse } from '../../../lib/types';

export function OverviewTab({ group }: { group: GroupResponse }) {
  const { data, isLoading, isError, error, refetch } = useGroupSummaryReport(group.id);

  if (isLoading) return <Spinner />;
  if (isError) return <ErrorState message={getErrorMessage(error)} onRetry={refetch} />;
  if (!data) return null;

  const stats = [
    { label: 'الأعضاء النشطين', value: `${formatNumber(data.activeMembers)} / ${formatNumber(data.totalMembers)}`, icon: Users2 },
    { label: 'الدورات المكتملة', value: `${formatNumber(data.completedCycles)} / ${formatNumber(data.totalCycles)}`, icon: CalendarCheck2 },
    { label: 'إجمالي المحصّل', value: formatCurrency(data.totalCollected, data.currency), icon: TrendingUp },
    { label: 'نسبة الإنجاز', value: `${data.completionPercentage.toFixed(0)}%`, icon: PieChart },
  ];

  return (
    <div className="space-y-5">
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        {stats.map((s) => (
          <div key={s.label} className="rounded-xl border border-nile-100 dark:border-nile-800 p-4">
            <div className="flex items-center gap-2 text-nile-700/60 dark:text-sand-200/60">
              <s.icon className="size-4" />
              <span className="text-xs">{s.label}</span>
            </div>
            <p className="mt-2 font-display text-lg font-bold text-nile-950 dark:text-sand-50">{s.value}</p>
          </div>
        ))}
      </div>

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
        <div className="rounded-xl bg-warning-100/50 p-4 dark:bg-warning-600/10">
          <p className="text-xs text-nile-700/60 dark:text-sand-200/60">إجمالي المستحق</p>
          <p className="mt-1 font-display text-lg font-bold text-warning-600">
            {formatCurrency(data.totalOutstanding, data.currency)}
          </p>
        </div>
        <div className="rounded-xl bg-info-100/50 p-4 dark:bg-info-600/10">
          <p className="text-xs text-nile-700/60 dark:text-sand-200/60">إجمالي الدفعات المستحقة (Payouts)</p>
          <p className="mt-1 font-display text-lg font-bold text-info-600">
            {formatCurrency(data.totalPayouts, data.currency)}
          </p>
        </div>
        <div className="rounded-xl bg-danger-100/50 p-4 dark:bg-danger-600/10">
          <p className="text-xs text-nile-700/60 dark:text-sand-200/60">أقساط متأخرة</p>
          <p className="mt-1 font-display text-lg font-bold text-danger-600">
            {formatNumber(data.overdueInstallmentsCount)}
          </p>
        </div>
      </div>

      <div className="h-2 w-full overflow-hidden rounded-full bg-nile-100 dark:bg-nile-800">
        <div
          className="h-full rounded-full bg-gradient-to-l from-gold-500 to-nile-700 dark:from-gold-400 dark:to-nile-500"
          style={{ width: `${Math.min(100, data.completionPercentage)}%` }}
        />
      </div>
    </div>
  );
}
