import { LifeBuoy, Star } from 'lucide-react';
import { Card } from '../ui/Card';
import { ErrorState } from '../ui/Feedback';
import type { SupportStats } from '../../lib/types';

interface SupportQueueHealthProps {
  stats: SupportStats | undefined;
  loading: boolean;
  errorMessage?: string;
  onRetry: () => void;
}

/**
 * The support queue's "how are we doing right now" card - mirrors
 * WalletSummary's shape (headline number, a proportion bar, two
 * highlighted tiles, a full breakdown strip along the bottom) so the app's
 * two "dashboard hero card" surfaces feel like the same product, not two
 * different card kits bolted together.
 *
 * The proportion bar only covers *active* tickets (Open/InProgress/
 * WaitingForCustomer) - Resolved/Closed are finished business, and mixing
 * them into "where is today's workload sitting" would wash out the one
 * question this bar exists to answer.
 */
export function SupportQueueHealth({ stats, loading, errorMessage, onRetry }: SupportQueueHealthProps) {
  if (errorMessage) {
    return (
      <Card>
        <ErrorState message={errorMessage} onRetry={onRetry} />
      </Card>
    );
  }

  const open = stats?.open ?? 0;
  const inProgress = stats?.inProgress ?? 0;
  const waiting = stats?.waitingForCustomer ?? 0;
  const resolved = stats?.resolved ?? 0;
  const closed = stats?.closed ?? 0;
  const unassigned = stats?.unassignedActive ?? 0;
  const activeTotal = open + inProgress + waiting;
  const show = (value: number) => (loading ? '...' : value.toLocaleString('ar-EG'));

  const share = (value: number) => (activeTotal > 0 ? (value / activeTotal) * 100 : 0);

  const breakdown = [
    { label: 'مفتوحة', value: open },
    { label: 'قيد المعالجة', value: inProgress },
    { label: 'بانتظار العميل', value: waiting },
    { label: 'تم الحل', value: resolved },
    { label: 'مغلقة', value: closed },
  ];

  return (
    <Card>
      <div className="flex flex-wrap items-start justify-between gap-4 p-5">
        <div className="flex items-center gap-3">
          <span className="flex size-12 items-center justify-center rounded-full bg-nile-800 text-white">
            <LifeBuoy className="size-5" />
          </span>
          <div>
            <p className="text-xs text-nile-700/60 dark:text-sand-200/60">التذاكر النشطة الآن</p>
            <p className="font-display text-3xl font-extrabold text-nile-950 dark:text-sand-50">{show(activeTotal)}</p>
          </div>
        </div>
        {stats && stats.ratedCount > 0 && (
          <div className="flex items-center gap-1.5 rounded-full bg-gold-100 px-3 py-1.5 text-sm font-bold text-gold-700 dark:bg-gold-600/15 dark:text-gold-200">
            <Star className="size-4 fill-current" />
            {stats.averageRating?.toFixed(1)}
            <span className="text-xs font-medium opacity-70">({stats.ratedCount.toLocaleString('ar-EG')} تقييم)</span>
          </div>
        )}
      </div>

      {/* Where today's active workload sits: new vs. being worked vs. waiting on the member */}
      <div className="px-5">
        <div
          role="img"
          aria-label={`${open} مفتوحة، ${inProgress} قيد المعالجة، ${waiting} بانتظار العميل`}
          className="flex h-2 overflow-hidden rounded-full bg-nile-100 dark:bg-nile-800"
        >
          {activeTotal > 0 && (
            <>
              <div className="bg-info-600" style={{ width: `${share(open)}%` }} />
              <div className="bg-nile-500" style={{ width: `${share(inProgress)}%` }} />
              <div className="bg-gold-600" style={{ width: `${share(waiting)}%` }} />
            </>
          )}
        </div>
      </div>

      <div className="grid gap-3 p-5 sm:grid-cols-2">
        <div
          className={
            unassigned > 0
              ? 'rounded-xl border border-gold-400 bg-gold-50 p-4 dark:border-gold-600/50 dark:bg-gold-600/10'
              : 'rounded-xl border border-nile-100 p-4 dark:border-nile-800'
          }
        >
          <p className="flex items-center gap-2 text-xs font-medium text-nile-700/70 dark:text-sand-200/70">
            <span className="size-2 rounded-full bg-gold-600" />
            بدون مسؤول
          </p>
          <p className="mt-1 font-display text-xl font-bold text-nile-950 dark:text-sand-50">{show(unassigned)}</p>
          <p className="mt-1 text-xs text-nile-700/60 dark:text-sand-200/60">
            {unassigned > 0 ? 'تذاكر نشطة محتاجة أول رد.' : 'كل التذاكر النشطة ليها مسؤول.'}
          </p>
        </div>

        <div className="rounded-xl border border-nile-100 p-4 dark:border-nile-800">
          <p className="flex items-center gap-2 text-xs font-medium text-nile-700/70 dark:text-sand-200/70">
            <span className="size-2 rounded-full bg-info-600" />
            بانتظار ردك (العميل)
          </p>
          <p className="mt-1 font-display text-xl font-bold text-nile-950 dark:text-sand-50">{show(waiting)}</p>
          <p className="mt-1 text-xs text-nile-700/60 dark:text-sand-200/60">تذاكر رد عليها فريق الدعم وبتستنى العميل.</p>
        </div>
      </div>

      <dl className="grid grid-cols-2 gap-px overflow-hidden rounded-b-card border-t border-nile-100 bg-nile-100 dark:border-nile-800 dark:bg-nile-800 sm:grid-cols-5">
        {breakdown.map((item) => (
          <div key={item.label} className="bg-white px-5 py-3 dark:bg-nile-900">
            <dt className="text-xs text-nile-700/60 dark:text-sand-200/60">{item.label}</dt>
            <dd className="mt-0.5 text-sm font-semibold text-nile-950 dark:text-sand-50">{show(item.value)}</dd>
          </div>
        ))}
      </dl>
    </Card>
  );
}
