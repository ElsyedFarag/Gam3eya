import { useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import toast from 'react-hot-toast';
import { ArrowRight, Send, Star, StickyNote } from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Select, Textarea } from '../../components/ui/Input';
import { ErrorState, Spinner, ConfirmDialog } from '../../components/ui/Feedback';
import { cx, formatDateTime, timeAgo } from '../../lib/utils';
import { getErrorMessage } from '../../lib/api';
import { useStaffAccess } from '../../hooks/useStaffAccess';
import { P } from '../../lib/permissions';
import { useAuthStore } from '../../store/authStore';
import {
  useCloseSupportTicket,
  useRateSupportTicket,
  useReplySupportTicket,
  useSupportTicket,
  useUpdateSupportTicket,
} from '../../hooks/useSupport';
import type { SupportTicketDetail, SupportTicketPriority, SupportTicketStatus } from '../../lib/types';

const statusLabel: Record<SupportTicketStatus, string> = {
  Open: 'مفتوحة',
  InProgress: 'قيد المعالجة',
  WaitingForCustomer: 'بانتظار ردك',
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

function initials(name: string) {
  const parts = name.trim().split(/\s+/);
  return ((parts[0]?.[0] ?? '') + (parts[1]?.[0] ?? '')).toUpperCase() || '؟';
}

/**
 * One ticket's conversation, shared by a member (their own ticket) and
 * support staff - the backend already decides what each side may see
 * (internal notes, contact details); the only UI difference here is the
 * admin-only management strip and which actions (close/rate) are offered.
 *
 * The thread itself is deliberately built as a real two-sided
 * conversation (avatar initials, one side per role, a distinct full-width
 * treatment for staff-only internal notes) rather than a flat list of
 * "message cards" - a support ticket's whole point is a back-and-forth
 * between two people, and it should read like one.
 */
export default function SupportTicketDetailPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  // Staff view = anyone who may handle tickets (Support role, Admin, SuperAdmin), not only Admin/SuperAdmin.
  const isGlobalAdmin = useStaffAccess().can(P.SupportHandle);
  const { data: ticket, isLoading, isError, error, refetch } = useSupportTicket(id);

  const [reply, setReply] = useState('');
  const [isInternalNote, setIsInternalNote] = useState(false);
  const [closeConfirmOpen, setCloseConfirmOpen] = useState(false);
  const [rating, setRating] = useState(0);
  const [ratingComment, setRatingComment] = useState('');

  const replyMutation = useReplySupportTicket(id ?? '');
  const closeMutation = useCloseSupportTicket(id ?? '');
  const rateMutation = useRateSupportTicket(id ?? '');

  if (isLoading) return <Spinner />;
  if (isError || !ticket) return <ErrorState message={getErrorMessage(error)} onRetry={refetch} />;

  const isOwner = !isGlobalAdmin;
  const canReply = ticket.status !== 'Closed';
  const canClose = isOwner && ticket.status !== 'Closed';
  const canRate = isOwner && (ticket.status === 'Resolved' || ticket.status === 'Closed') && !ticket.rating;

  function handleReply() {
    if (!reply.trim()) return;
    replyMutation.mutate(
      { body: reply.trim(), isInternalNote },
      {
        onSuccess: () => {
          setReply('');
          setIsInternalNote(false);
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  function handleClose() {
    closeMutation.mutate(undefined, {
      onSuccess: () => {
        setCloseConfirmOpen(false);
        toast.success('تم إغلاق التذكرة');
      },
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  }

  function handleRate() {
    if (rating < 1) return;
    rateMutation.mutate(
      { rating, comment: ratingComment.trim() || undefined },
      {
        onSuccess: () => toast.success('شكرًا لتقييمك'),
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <div className="space-y-4">
      <button
        onClick={() => navigate(isGlobalAdmin ? '/admin/support' : '/support')}
        className="flex items-center gap-1.5 text-sm font-medium text-nile-700/70 hover:text-nile-950 dark:text-sand-200/70 dark:hover:text-sand-50"
      >
        <ArrowRight className="size-4" />
        رجوع
      </button>

      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">{ticket.subject}</h1>
          <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">
            {ticket.ticketNumber}
            {isGlobalAdmin && <> · {ticket.userFullName}</>}
            {' · فُتحت '}
            {timeAgo(ticket.createdAt)}
          </p>
        </div>
        <Badge tone={statusTone[ticket.status]}>{statusLabel[ticket.status]}</Badge>
      </div>

      {isGlobalAdmin && <AdminManagementPanel ticket={ticket} />}

      <Card className="overflow-hidden">
        <div className="max-h-[55vh] space-y-4 overflow-y-auto p-4 sm:p-5">
          {ticket.messages.map((m) =>
            m.isInternalNote ? (
              <div
                key={m.id}
                className="flex items-start gap-2 rounded-xl border border-dashed border-gold-400 bg-gold-100/50 px-3.5 py-2.5 text-sm text-gold-700 dark:border-gold-600/50 dark:bg-gold-600/10 dark:text-gold-200"
              >
                <StickyNote className="mt-0.5 size-4 shrink-0" />
                <div className="min-w-0">
                  <p className="text-xs font-semibold opacity-80">{m.senderName} · ملاحظة داخلية</p>
                  <p className="mt-0.5 whitespace-pre-wrap">{m.body}</p>
                </div>
              </div>
            ) : (
              <div key={m.id} className={cx('flex items-end gap-2', m.isFromStaff ? 'flex-row-reverse' : '')}>
                <span
                  className={cx(
                    'flex size-8 shrink-0 items-center justify-center rounded-full text-[11px] font-bold text-white',
                    m.isFromStaff ? 'bg-nile-800' : 'bg-gold-600',
                  )}
                >
                  {initials(m.senderName)}
                </span>
                <div
                  className={cx(
                    'max-w-[75%] rounded-2xl px-4 py-2.5 text-sm',
                    m.isFromStaff
                      ? 'rounded-bl-md bg-nile-50 text-nile-950 dark:bg-nile-800 dark:text-sand-50'
                      : 'rounded-br-md bg-nile-900 text-sand-50 dark:bg-nile-700',
                  )}
                >
                  <p className="whitespace-pre-wrap">{m.body}</p>
                  <p className={cx('mt-1 text-[11px]', m.isFromStaff ? 'text-nile-700/50 dark:text-sand-200/50' : 'text-sand-100/60')}>
                    {formatDateTime(m.createdAt)}
                  </p>
                </div>
              </div>
            ),
          )}
        </div>

        {canReply ? (
          <div className="space-y-2 border-t border-nile-100 p-4 dark:border-nile-800">
            <Textarea
              value={reply}
              onChange={(e) => setReply(e.target.value)}
              rows={3}
              maxLength={4000}
              placeholder={isInternalNote ? 'ملاحظة داخلية لفريق الدعم فقط...' : 'اكتب ردك هنا...'}
            />
            <div className="flex items-center justify-between gap-2">
              {isGlobalAdmin ? (
                <label className="flex items-center gap-1.5 text-xs font-medium text-nile-700/70 dark:text-sand-200/70">
                  <input
                    type="checkbox"
                    checked={isInternalNote}
                    onChange={(e) => setIsInternalNote(e.target.checked)}
                    className="rounded"
                  />
                  ملاحظة داخلية (لن يراها العميل)
                </label>
              ) : (
                <span />
              )}
              <Button
                onClick={handleReply}
                loading={replyMutation.isPending}
                disabled={!reply.trim()}
                icon={<Send className="size-4" />}
              >
                إرسال
              </Button>
            </div>
          </div>
        ) : (
          <p className="border-t border-nile-100 p-4 text-center text-sm text-nile-700/60 dark:border-nile-800 dark:text-sand-200/60">
            هذه التذكرة مغلقة.
          </p>
        )}
      </Card>

      {canClose && (
        <div className="flex justify-end">
          <Button variant="outline" onClick={() => setCloseConfirmOpen(true)}>
            إغلاق التذكرة
          </Button>
        </div>
      )}

      {canRate && (
        <Card className="space-y-3 p-5">
          <h3 className="font-display font-bold text-nile-950 dark:text-sand-50">قيّم خدمة الدعم</h3>
          <div className="flex items-center gap-1">
            {[1, 2, 3, 4, 5].map((n) => (
              <button key={n} type="button" onClick={() => setRating(n)} aria-label={`${n} من 5`}>
                <Star className={cx('size-7', n <= rating ? 'fill-gold-500 text-gold-500' : 'text-nile-200 dark:text-nile-700')} />
              </button>
            ))}
          </div>
          <Textarea
            value={ratingComment}
            onChange={(e) => setRatingComment(e.target.value)}
            rows={2}
            maxLength={1000}
            placeholder="تعليق (اختياري)"
          />
          <div className="flex justify-end">
            <Button onClick={handleRate} loading={rateMutation.isPending} disabled={rating < 1}>
              إرسال التقييم
            </Button>
          </div>
        </Card>
      )}

      {ticket.rating && (
        <Card className="flex items-center gap-2 p-4">
          <span className="text-sm font-medium text-nile-700/70 dark:text-sand-200/70">تقييمك:</span>
          <span className="inline-flex items-center gap-1 text-gold-600">
            <Star className="size-4 fill-current" /> {ticket.rating}
          </span>
          {ticket.ratingComment && <span className="text-sm text-nile-700/60 dark:text-sand-200/60">— {ticket.ratingComment}</span>}
        </Card>
      )}

      <ConfirmDialog
        open={closeConfirmOpen}
        title="إغلاق التذكرة"
        description="هل أنت متأكد؟ لو المشكلة رجعت تظهر، هتحتاج تفتح تذكرة جديدة."
        confirmLabel="إغلاق"
        onConfirm={handleClose}
        onClose={() => setCloseConfirmOpen(false)}
        loading={closeMutation.isPending}
      />
    </div>
  );
}

const priorityLabel: Record<SupportTicketPriority, string> = {
  Low: 'منخفضة',
  Normal: 'عادية',
  High: 'عالية',
  Urgent: 'عاجلة',
};

/** Staff-only status/priority/self-assign controls, shown above the conversation. */
function AdminManagementPanel({ ticket }: { ticket: SupportTicketDetail }) {
  const update = useUpdateSupportTicket(ticket.id);
  const currentUserId = useAuthStore((s) => s.user?.userId);
  const isAssignedToMe = ticket.assignedToUserId === currentUserId;

  function handleChange(input: Parameters<typeof update.mutate>[0]) {
    update.mutate(input, { onError: (err) => toast.error(getErrorMessage(err)) });
  }

  return (
    <Card className="grid grid-cols-1 gap-4 p-4 sm:grid-cols-3">
      <div>
        <Select
          label="الحالة"
          value={ticket.status}
          onChange={(e) => handleChange({ status: e.target.value as SupportTicketStatus })}
        >
          {Object.entries(statusLabel).map(([k, v]) => (
            <option key={k} value={k}>
              {v}
            </option>
          ))}
        </Select>
      </div>
      <div>
        <Select
          label="الأولوية"
          value={ticket.priority}
          onChange={(e) => handleChange({ priority: e.target.value as SupportTicketPriority })}
        >
          {Object.entries(priorityLabel).map(([k, v]) => (
            <option key={k} value={k}>
              {v}
            </option>
          ))}
        </Select>
      </div>
      <div className="flex flex-col justify-center gap-1.5">
        <span className="text-sm font-medium text-nile-900 dark:text-sand-100">المسؤول</span>
        {ticket.assignedToUserId ? (
          <div className="flex items-center justify-between gap-2">
            <span className="text-sm text-nile-950 dark:text-sand-50">{ticket.assignedToName}</span>
            <Button variant="outline" size="sm" onClick={() => handleChange({ clearAssignment: true })}>
              إلغاء التعيين
            </Button>
          </div>
        ) : (
          <Button
            variant="outline"
            size="sm"
            loading={update.isPending}
            onClick={() => currentUserId && handleChange({ assignedToUserId: currentUserId })}
          >
            تعيين لنفسي
          </Button>
        )}
        {ticket.assignedToUserId && !isAssignedToMe && (
          <Button
            variant="ghost"
            size="sm"
            loading={update.isPending}
            onClick={() => currentUserId && handleChange({ assignedToUserId: currentUserId })}
          >
            تولّي التذكرة بدلًا منه
          </Button>
        )}
      </div>
    </Card>
  );
}
