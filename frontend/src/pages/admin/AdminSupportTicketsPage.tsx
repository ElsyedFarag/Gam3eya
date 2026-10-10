import { useState } from 'react';
import { Link } from 'react-router-dom';
import { LifeBuoy, Search, Star } from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Select, Input } from '../../components/ui/Input';
import { Table, type Column } from '../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, TableSkeleton } from '../../components/ui/Feedback';
import { SupportQueueHealth } from '../../components/support/SupportQueueHealth';
import { useAdminSupportTickets, useSupportStats } from '../../hooks/useSupport';
import { getErrorMessage } from '../../lib/api';
import { cx, timeAgo } from '../../lib/utils';
import type {
  AdminSupportTicketListItem,
  SupportTicketCategory,
  SupportTicketPriority,
  SupportTicketStatus,
} from '../../lib/types';

const statusLabel: Record<SupportTicketStatus, string> = {
  Open: 'مفتوحة',
  InProgress: 'قيد المعالجة',
  WaitingForCustomer: 'بانتظار العميل',
  Resolved: 'تم الحل',
  Closed: 'مغلقة',
};

const statusTone: Record<SupportTicketStatus, 'warning' | 'success' | 'info' | 'neutral'> = {
  Open: 'info',
  InProgress: 'info',
  WaitingForCustomer: 'warning',
  Resolved: 'success',
  Closed: 'neutral',
};

const priorityLabel: Record<SupportTicketPriority, string> = {
  Low: 'منخفضة',
  Normal: 'عادية',
  High: 'عالية',
  Urgent: 'عاجلة',
};

// Urgent gets a solid, filled badge - the one status/priority anywhere in
// this feature that intentionally breaks from the soft-tint badge
// language, because it's the one thing in a support queue that should
// visually interrupt a skim down the list rather than blend into it.
const priorityBadgeClass: Record<SupportTicketPriority, string> = {
  Low: 'bg-nile-100 text-nile-700 dark:bg-nile-800 dark:text-sand-200',
  Normal: 'bg-info-100 text-info-600 dark:bg-info-600/20 dark:text-info-100',
  High: 'bg-warning-100 text-warning-600 dark:bg-warning-600/20 dark:text-warning-100',
  Urgent: 'bg-danger-600 text-white',
};

const categoryLabel: Record<SupportTicketCategory, string> = {
  General: 'عام',
  Account: 'الحساب',
  Payment: 'المدفوعات',
  Wallet: 'المحفظة',
  Group: 'الجمعية',
  Technical: 'تقني',
  Other: 'أخرى',
};

const statusFilters: (SupportTicketStatus | 'all')[] = ['all', 'Open', 'InProgress', 'WaitingForCustomer', 'Resolved', 'Closed'];

export default function AdminSupportTicketsPage() {
  const [status, setStatus] = useState<SupportTicketStatus | 'all'>('all');
  const [priority, setPriority] = useState<SupportTicketPriority | ''>('');
  const [assignee, setAssignee] = useState<'me' | 'unassigned' | ''>('');
  const [search, setSearch] = useState('');
  const [pageNumber, setPageNumber] = useState(1);

  const stats = useSupportStats();
  const { data, isLoading, isError, error, refetch } = useAdminSupportTickets({
    status: status === 'all' ? undefined : status,
    priority: priority || undefined,
    assignee,
    search,
    pageNumber,
  });

  const columns: Column<AdminSupportTicketListItem>[] = [
    {
      header: 'التذكرة',
      cell: (t) => (
        <div>
          <p className="font-medium text-nile-950 dark:text-sand-50">{t.subject}</p>
          <p className="text-xs text-nile-700/50 dark:text-sand-200/50">
            {t.ticketNumber} · {categoryLabel[t.category]}
          </p>
        </div>
      ),
    },
    {
      header: 'العميل',
      cell: (t) => (
        <div>
          <p className="text-nile-950 dark:text-sand-50">{t.userFullName}</p>
          {t.userEmail && <p className="text-xs text-nile-700/50 dark:text-sand-200/50">{t.userEmail}</p>}
        </div>
      ),
    },
    {
      header: 'الأولوية',
      cell: (t) => (
        <span className={cx('inline-flex items-center rounded-full px-2.5 py-0.5 text-xs font-semibold', priorityBadgeClass[t.priority])}>
          {priorityLabel[t.priority]}
        </span>
      ),
    },
    { header: 'الحالة', cell: (t) => <Badge tone={statusTone[t.status]}>{statusLabel[t.status]}</Badge> },
    {
      header: 'المسؤول',
      cell: (t) => t.assignedToName ?? <span className="text-nile-700/40 dark:text-sand-200/40">غير معيّن</span>,
    },
    { header: 'آخر نشاط', cell: (t) => timeAgo(t.lastMessageAt) },
    {
      header: 'التقييم',
      cell: (t) =>
        t.rating ? (
          <span className="inline-flex items-center gap-1 text-gold-600">
            <Star className="size-3.5 fill-current" /> {t.rating}
          </span>
        ) : (
          <span className="text-nile-700/40 dark:text-sand-200/40">—</span>
        ),
    },
    {
      header: '',
      cell: (t) => (
        <Link to={`/support/tickets/${t.id}`}>
          <Button variant="outline" size="sm">
            فتح
          </Button>
        </Link>
      ),
    },
  ];

  return (
    <div className="space-y-4">
      <div>
        <h1 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">تذاكر الدعم الفني</h1>
        <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">إدارة ومتابعة كل تذاكر الدعم الواردة من الأعضاء.</p>
      </div>

      <SupportQueueHealth
        stats={stats.data}
        loading={stats.isLoading}
        errorMessage={stats.isError ? getErrorMessage(stats.error) : undefined}
        onRetry={stats.refetch}
      />

      <Card className="space-y-3 p-4">
        <div className="flex flex-wrap gap-1.5">
          {statusFilters.map((s) => (
            <button
              key={s}
              onClick={() => {
                setStatus(s);
                setPageNumber(1);
              }}
              className={cx(
                'rounded-full px-3.5 py-1.5 text-xs font-semibold transition-colors',
                status === s
                  ? 'bg-nile-800 text-white'
                  : 'bg-sand-50 text-nile-700/70 hover:bg-nile-50 dark:bg-nile-950 dark:text-sand-200/70 dark:hover:bg-nile-800',
              )}
            >
              {s === 'all' ? 'الكل' : statusLabel[s]}
            </button>
          ))}
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Input
            icon={<Search />}
            placeholder="بحث بالاسم أو الإيميل أو رقم التذكرة"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPageNumber(1);
            }}
            className="min-w-[220px] flex-1"
          />
          <Select
            value={assignee}
            onChange={(e) => {
              setAssignee(e.target.value as typeof assignee);
              setPageNumber(1);
            }}
            className="w-auto"
          >
            <option value="">كل التذاكر</option>
            <option value="me">تذاكري</option>
            <option value="unassigned">بدون مسؤول</option>
          </Select>
          <Select
            value={priority}
            onChange={(e) => {
              setPriority(e.target.value as SupportTicketPriority | '');
              setPageNumber(1);
            }}
            className="w-auto"
          >
            <option value="">كل الأولويات</option>
            {Object.entries(priorityLabel).map(([k, v]) => (
              <option key={k} value={k}>
                {v}
              </option>
            ))}
          </Select>
        </div>
      </Card>

      <Card>
        {isLoading ? (
          <TableSkeleton rows={6} columns={7} />
        ) : isError ? (
          <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState icon={<LifeBuoy className="size-6" />} title="لا توجد تذاكر" description="لا توجد تذاكر مطابقة لهذا الفلتر." />
        ) : (
          <>
            <Table columns={columns} rows={data.items} keyExtractor={(t) => t.id} />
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
    </div>
  );
}
