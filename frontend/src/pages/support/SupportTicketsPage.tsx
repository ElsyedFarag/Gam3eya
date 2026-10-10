import { useState } from 'react';
import { Link } from 'react-router-dom';
import toast from 'react-hot-toast';
import {
  CreditCard,
  HelpCircle,
  LifeBuoy,
  MessagesSquare,
  Plus,
  UserCircle,
  Users2,
  Wallet as WalletIcon,
  Wrench,
} from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Input, Textarea } from '../../components/ui/Input';
import { EmptyState, ErrorState, Pagination, TableSkeleton } from '../../components/ui/Feedback';
import { Modal } from '../../components/ui/Modal';
import { useCreateSupportTicket, useMySupportTickets } from '../../hooks/useSupport';
import { getErrorMessage } from '../../lib/api';
import { cx, timeAgo } from '../../lib/utils';
import type { SupportTicketCategory, SupportTicketListItem, SupportTicketStatus } from '../../lib/types';

const statusLabel: Record<SupportTicketStatus, string> = {
  Open: 'مفتوحة',
  InProgress: 'قيد المعالجة',
  WaitingForCustomer: 'بانتظار ردك',
  Resolved: 'تم الحل',
  Closed: 'مغلقة',
};

// The color a ticket's left-edge accent + status dot take - encodes where
// the ball is, at a glance, down a whole list: gold means "we're waiting
// on you specifically", not just "open".
const statusAccent: Record<SupportTicketStatus, string> = {
  Open: 'bg-info-600',
  InProgress: 'bg-info-600',
  WaitingForCustomer: 'bg-gold-600',
  Resolved: 'bg-success-600',
  Closed: 'bg-nile-300 dark:bg-nile-700',
};

const categoryMeta: Record<SupportTicketCategory, { label: string; icon: typeof HelpCircle }> = {
  General: { label: 'استفسار عام', icon: HelpCircle },
  Account: { label: 'الحساب', icon: UserCircle },
  Payment: { label: 'المدفوعات', icon: CreditCard },
  Wallet: { label: 'المحفظة', icon: WalletIcon },
  Group: { label: 'الجمعية', icon: Users2 },
  Technical: { label: 'مشكلة تقنية', icon: Wrench },
  Other: { label: 'أخرى', icon: LifeBuoy },
};

const statusFilters: (SupportTicketStatus | 'all')[] = ['all', 'Open', 'InProgress', 'WaitingForCustomer', 'Resolved', 'Closed'];

/**
 * Member-facing support home. A short list of someone's own tickets reads
 * better as an inbox (one glance: what's it about, whose turn is it, how
 * long ago) than as a dense data table - Table.tsx's built-in card-on-
 * mobile behavior was designed for tabular admin data, not a personal
 * list this short.
 */
export default function SupportTicketsPage() {
  const [status, setStatus] = useState<SupportTicketStatus | 'all'>('all');
  const [pageNumber, setPageNumber] = useState(1);
  const [createOpen, setCreateOpen] = useState(false);

  const { data, isLoading, isError, error, refetch } = useMySupportTickets(
    status === 'all' ? '' : status,
    pageNumber,
  );

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="flex items-start gap-3">
          <span className="flex size-11 shrink-0 items-center justify-center rounded-full bg-nile-800 text-white">
            <LifeBuoy className="size-5" />
          </span>
          <div>
            <h1 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">الدعم الفني</h1>
            <p className="mt-0.5 text-sm text-nile-700/60 dark:text-sand-200/60">
              عندك مشكلة أو سؤال؟ افتح تذكرة وفريقنا هيرد عليك.
            </p>
          </div>
        </div>
        <Button onClick={() => setCreateOpen(true)} icon={<Plus className="size-4" />}>
          تذكرة جديدة
        </Button>
      </div>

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
                : 'bg-white text-nile-700/70 border border-nile-100 hover:bg-nile-50 dark:bg-nile-900 dark:text-sand-200/70 dark:border-nile-800 dark:hover:bg-nile-800',
            )}
          >
            {s === 'all' ? 'الكل' : statusLabel[s]}
          </button>
        ))}
      </div>

      <Card>
        {isLoading ? (
          <TableSkeleton rows={4} columns={3} />
        ) : isError ? (
          <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState
            icon={<MessagesSquare className="size-6" />}
            title={status === 'all' ? 'لا توجد تذاكر' : 'لا توجد تذاكر بهذه الحالة'}
            description={
              status === 'all'
                ? 'لسه مفتحتش أي تذكرة دعم. لو عندك مشكلة أو سؤال، ابدأ تذكرة جديدة.'
                : undefined
            }
            action={
              status === 'all' && (
                <Button onClick={() => setCreateOpen(true)} icon={<Plus className="size-4" />}>
                  تذكرة جديدة
                </Button>
              )
            }
          />
        ) : (
          <>
            <ul className="divide-y divide-nile-50 dark:divide-nile-800">
              {data.items.map((ticket) => (
                <TicketRow key={ticket.id} ticket={ticket} />
              ))}
            </ul>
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

      {createOpen && <CreateTicketModal onClose={() => setCreateOpen(false)} />}
    </div>
  );
}

function TicketRow({ ticket }: { ticket: SupportTicketListItem }) {
  const needsAttention = ticket.status === 'WaitingForCustomer';
  const CategoryIcon = categoryMeta[ticket.category].icon;

  return (
    <li className="relative">
      <span className={cx('absolute inset-y-0 right-0 w-1', statusAccent[ticket.status])} aria-hidden />
      <Link
        to={`/support/tickets/${ticket.id}`}
        className="flex items-center gap-3 py-3.5 pr-4 pl-4 transition-colors hover:bg-nile-50/60 dark:hover:bg-nile-800/40"
      >
        <span className="flex size-10 shrink-0 items-center justify-center rounded-full bg-nile-50 text-nile-700 dark:bg-nile-800 dark:text-sand-200">
          <CategoryIcon className="size-4.5" />
        </span>
        <div className="min-w-0 flex-1">
          <div className="flex items-center gap-2">
            <p className={cx('truncate text-sm', needsAttention ? 'font-bold text-nile-950 dark:text-sand-50' : 'font-medium text-nile-900 dark:text-sand-100')}>
              {ticket.subject}
            </p>
            {needsAttention && <span className="size-1.5 shrink-0 rounded-full bg-gold-600" aria-label="بانتظار ردك" />}
          </div>
          <p className="mt-0.5 truncate text-xs text-nile-700/50 dark:text-sand-200/50">
            {ticket.ticketNumber} · {categoryMeta[ticket.category].label}
          </p>
        </div>
        <div className="flex shrink-0 flex-col items-end gap-1">
          <Badge tone={needsAttention ? 'warning' : ticket.status === 'Resolved' ? 'success' : ticket.status === 'Closed' ? 'neutral' : 'info'}>
            {statusLabel[ticket.status]}
          </Badge>
          <span className="text-[11px] text-nile-700/50 dark:text-sand-200/50">{timeAgo(ticket.lastMessageAt)}</span>
        </div>
      </Link>
    </li>
  );
}

function CreateTicketModal({ onClose }: { onClose: () => void }) {
  const [subject, setSubject] = useState('');
  const [category, setCategory] = useState<SupportTicketCategory>('General');
  const [message, setMessage] = useState('');
  const createTicket = useCreateSupportTicket();

  function handleSubmit() {
    createTicket.mutate(
      { subject: subject.trim(), category, message: message.trim() },
      {
        onSuccess: (result) => {
          toast.success(`تم فتح التذكرة ${result?.ticketNumber ?? ''}`);
          onClose();
          if (result?.id) window.location.assign(`/support/tickets/${result.id}`);
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <Modal
      open
      onClose={onClose}
      title="فتح تذكرة دعم جديدة"
      subtitle="اشرح مشكلتك بالتفصيل عشان فريق الدعم يقدر يساعدك بسرعة"
      footer={
        <>
          <Button variant="outline" onClick={onClose}>
            إلغاء
          </Button>
          <Button
            onClick={handleSubmit}
            loading={createTicket.isPending}
            disabled={subject.trim().length === 0 || message.trim().length < 10}
          >
            إرسال
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        <Input
          label="عنوان التذكرة"
          value={subject}
          onChange={(e) => setSubject(e.target.value)}
          placeholder="مثال: تأخر ظهور دفعة في المحفظة"
          maxLength={150}
          required
        />

        <div>
          <span className="mb-1.5 block text-sm font-medium text-nile-900 dark:text-sand-100">التصنيف</span>
          <div className="grid grid-cols-3 gap-2 sm:grid-cols-4">
            {(Object.entries(categoryMeta) as [SupportTicketCategory, (typeof categoryMeta)[SupportTicketCategory]][]).map(
              ([key, meta]) => {
                const Icon = meta.icon;
                const selected = category === key;
                return (
                  <button
                    key={key}
                    type="button"
                    onClick={() => setCategory(key)}
                    className={cx(
                      'flex flex-col items-center gap-1.5 rounded-xl border px-2 py-3 text-center text-xs font-medium transition-colors',
                      selected
                        ? 'border-nile-800 bg-nile-800 text-white'
                        : 'border-nile-100 text-nile-700 hover:bg-nile-50 dark:border-nile-800 dark:text-sand-200 dark:hover:bg-nile-800',
                    )}
                  >
                    <Icon className="size-4.5" />
                    {meta.label}
                  </button>
                );
              },
            )}
          </div>
        </div>

        <Textarea
          label="تفاصيل المشكلة"
          value={message}
          onChange={(e) => setMessage(e.target.value)}
          rows={5}
          maxLength={4000}
          required
          hint="10 أحرف على الأقل"
        />
      </div>
    </Modal>
  );
}
