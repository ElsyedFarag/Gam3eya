import { AlertTriangle, Inbox, Loader2 } from 'lucide-react';
import { Button } from './Button';
import { Modal } from './Modal';

export function Spinner({ label = 'جاري التحميل...' }: { label?: string }) {
  return (
    <div className="flex flex-col items-center justify-center gap-3 py-16 text-nile-700/60 dark:text-sand-200/60">
      <Loader2 className="size-7 animate-spin text-nile-600 dark:text-nile-400" />
      <span className="text-sm">{label}</span>
    </div>
  );
}

/**
 * Placeholder rows shaped like a data table, shown while the real rows
 * load. Keeps the row height/columns stable so the page doesn't jump once
 * data arrives - friendlier than swapping the whole card for a spinner.
 */
export function TableSkeleton({ rows = 6, columns = 5 }: { rows?: number; columns?: number }) {
  return (
    <div className="animate-pulse divide-y divide-nile-50 dark:divide-nile-800">
      {Array.from({ length: rows }).map((_, r) => (
        <div key={r} className="flex items-center gap-6 px-5 py-4">
          {Array.from({ length: columns }).map((_, c) => (
            <div
              key={c}
              className="h-3.5 rounded-full bg-nile-100 dark:bg-nile-800"
              style={{ width: c === 0 ? '28%' : `${100 / columns / 1.6}%` }}
            />
          ))}
        </div>
      ))}
    </div>
  );
}

/** A single stat/metric card's loading placeholder - matches StatCard's layout. */
export function CardSkeleton({ className }: { className?: string }) {
  return (
    <div className={`animate-pulse rounded-card border border-nile-100 bg-white p-5 dark:border-nile-800 dark:bg-nile-900 ${className ?? ''}`}>
      <div className="h-3 w-20 rounded-full bg-nile-100 dark:bg-nile-800" />
      <div className="mt-3 h-6 w-28 rounded-full bg-nile-100 dark:bg-nile-800" />
      <div className="mt-2 h-2.5 w-16 rounded-full bg-nile-50 dark:bg-nile-800/60" />
    </div>
  );
}

export function ErrorState({ message, onRetry }: { message: string; onRetry?: () => void }) {
  return (
    <div className="flex flex-col items-center justify-center gap-3 py-16 text-center px-4">
      <div className="rounded-full bg-danger-100 p-3 dark:bg-danger-600/20">
        <AlertTriangle className="size-6 text-danger-600 dark:text-danger-100" />
      </div>
      <p className="text-sm font-medium text-nile-950 max-w-sm dark:text-sand-50">{message}</p>
      {onRetry && (
        <Button variant="outline" size="sm" onClick={onRetry}>
          إعادة المحاولة
        </Button>
      )}
    </div>
  );
}

export function EmptyState({
  title,
  description,
  action,
  icon,
}: {
  title: string;
  description?: string;
  action?: React.ReactNode;
  icon?: React.ReactNode;
}) {
  return (
    <div className="flex flex-col items-center justify-center gap-3 py-16 text-center px-4">
      <div className="rounded-full bg-nile-50 p-3.5 dark:bg-nile-800">{icon ?? <Inbox className="size-6 text-nile-500 dark:text-nile-300" />}</div>
      <div>
        <p className="text-sm font-semibold text-nile-950 dark:text-sand-50">{title}</p>
        {description && <p className="mt-1 text-sm text-nile-700/60 max-w-sm dark:text-sand-200/60">{description}</p>}
      </div>
      {action}
    </div>
  );
}

export function Pagination({
  pageNumber,
  totalPages,
  totalCount,
  pageSize,
  onPageChange,
}: {
  pageNumber: number;
  totalPages: number;
  totalCount: number;
  pageSize: number;
  onPageChange: (page: number) => void;
}) {
  if (totalPages <= 1) return null;
  const from = (pageNumber - 1) * pageSize + 1;
  const to = Math.min(pageNumber * pageSize, totalCount);

  return (
    <div className="flex flex-wrap items-center justify-between gap-3 border-t border-nile-100 px-5 py-3.5 dark:border-nile-800">
      <p className="text-xs text-nile-700/60 dark:text-sand-200/60">
        عرض <span className="font-semibold text-nile-900 dark:text-sand-100">{from}</span>-
        <span className="font-semibold text-nile-900 dark:text-sand-100">{to}</span> من{' '}
        <span className="font-semibold text-nile-900 dark:text-sand-100">{totalCount}</span>
      </p>
      <div className="flex items-center gap-1.5">
        <Button variant="outline" size="sm" disabled={pageNumber <= 1} onClick={() => onPageChange(pageNumber - 1)}>
          السابق
        </Button>
        <span className="px-2 text-xs font-medium text-nile-700 dark:text-sand-200">
          {pageNumber} / {totalPages}
        </span>
        <Button
          variant="outline"
          size="sm"
          disabled={pageNumber >= totalPages}
          onClick={() => onPageChange(pageNumber + 1)}
        >
          التالي
        </Button>
      </div>
    </div>
  );
}

export function ConfirmDialog({
  open,
  onClose,
  onConfirm,
  title,
  description,
  confirmLabel = 'تأكيد',
  danger = false,
  loading = false,
  reasonRequired = false,
  reason,
  onReasonChange,
}: {
  open: boolean;
  onClose: () => void;
  onConfirm: () => void;
  title: string;
  description?: string;
  confirmLabel?: string;
  danger?: boolean;
  loading?: boolean;
  reasonRequired?: boolean;
  reason?: string;
  onReasonChange?: (value: string) => void;
}) {
  return (
    <Modal
      open={open}
      onClose={onClose}
      title={title}
      subtitle={description}
      size="sm"
      footer={
        <>
          <Button variant="outline" onClick={onClose} disabled={loading}>
            إلغاء
          </Button>
          <Button
            variant={danger ? 'danger' : 'primary'}
            onClick={onConfirm}
            loading={loading}
            disabled={reasonRequired && !reason?.trim()}
          >
            {confirmLabel}
          </Button>
        </>
      }
    >
      {reasonRequired && (
        <label className="block">
          <span className="mb-1.5 block text-sm font-medium text-nile-900 dark:text-sand-100">
            السبب <span className="text-danger-600">*</span>
          </span>
          <textarea
            value={reason}
            onChange={(e) => onReasonChange?.(e.target.value)}
            className="w-full min-h-24 rounded-xl border border-nile-200 bg-white px-3.5 py-2.5 text-sm focus:border-nile-500 focus:ring-2 focus:ring-nile-500/15 dark:border-nile-700 dark:bg-nile-900 dark:text-sand-50"
            placeholder="اكتب سبب هذا الإجراء..."
          />
        </label>
      )}
    </Modal>
  );
}
