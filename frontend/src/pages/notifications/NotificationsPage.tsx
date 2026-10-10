import { useState } from 'react';
import { Bell, CheckCheck } from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Select } from '../../components/ui/Input';
import { EmptyState, ErrorState, Pagination, Spinner } from '../../components/ui/Feedback';
import { useMarkAllNotificationsRead, useMarkNotificationRead, useNotifications } from '../../hooks/useNotifications';
import { getErrorMessage } from '../../lib/api';
import { cx, formatDateTime, notificationTypeLabels } from '../../lib/utils';
import type { NotificationType } from '../../lib/types';

const readOptions = [
  { value: '', label: 'الكل' },
  { value: 'false', label: 'غير مقروءة' },
  { value: 'true', label: 'مقروءة' },
];

export default function NotificationsPage() {
  const [pageNumber, setPageNumber] = useState(1);
  const [readFilter, setReadFilter] = useState('');

  const { data, isLoading, isError, error, refetch } = useNotifications({
    pageNumber,
    pageSize: 15,
    isRead: readFilter === '' ? undefined : readFilter === 'true',
  });

  const markRead = useMarkNotificationRead();
  const markAllRead = useMarkAllNotificationsRead();

  return (
    <div className="space-y-5">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">الإشعارات</h2>
          <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">كل التنبيهات المتعلقة بجمعياتك</p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Select
            className="max-w-[150px]"
            value={readFilter}
            onChange={(e) => {
              setReadFilter(e.target.value);
              setPageNumber(1);
            }}
          >
            {readOptions.map((o) => (
              <option key={o.value} value={o.value}>
                {o.label}
              </option>
            ))}
          </Select>
          <Button
            variant="outline"
            size="sm"
            className="whitespace-nowrap"
            icon={<CheckCheck className="size-4" />}
            onClick={() => markAllRead.mutate()}
          >
            تعليم الكل كمقروء
          </Button>
        </div>
      </div>

      {isLoading ? (
        <Spinner />
      ) : isError ? (
        <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
      ) : !data || data.items.length === 0 ? (
        <Card>
          <EmptyState icon={<Bell className="size-6 text-nile-500" />} title="مفيش إشعارات" />
        </Card>
      ) : (
        <div className="space-y-2.5">
          {data.items.map((n) => (
            <Card
              key={n.id}
              className={cx('flex items-start gap-3 p-4', !n.isRead && 'border-nile-300 bg-nile-50 dark:bg-nile-800/40')}
            >
              <span
                className={cx(
                  'mt-1 size-2 shrink-0 rounded-full',
                  n.isRead ? 'bg-transparent' : 'bg-gold-600',
                )}
              />
              <div className="min-w-0 flex-1">
                <div className="flex flex-wrap items-center gap-2">
                  <p className="text-sm font-semibold text-nile-950 dark:text-sand-50">{n.title}</p>
                  <Badge tone="neutral" dot={false}>
                    {notificationTypeLabels[n.type as NotificationType] ?? n.type}
                  </Badge>
                </div>
                <p className="mt-1 break-words text-sm text-nile-700/70 dark:text-sand-200/70">{n.message}</p>
                <p className="mt-1.5 text-[11px] text-nile-700/40 dark:text-sand-200/40">{formatDateTime(n.createdAt)}</p>
              </div>
              {!n.isRead && (
                <button
                  onClick={() => markRead.mutate(n.id)}
                  className="shrink-0 rounded-lg px-2.5 py-1.5 text-xs font-semibold text-nile-700 dark:text-sand-200 hover:bg-sand-100 dark:hover:bg-nile-800"
                >
                  تعليم كمقروء
                </button>
              )}
            </Card>
          ))}
          <Card>
            <Pagination
              pageNumber={data.pageNumber}
              totalPages={data.totalPages}
              totalCount={data.totalCount}
              pageSize={data.pageSize}
              onPageChange={setPageNumber}
            />
          </Card>
        </div>
      )}
    </div>
  );
}
