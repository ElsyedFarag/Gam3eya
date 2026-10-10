import { useEffect } from 'react';
import { X } from 'lucide-react';
import { cx } from '../../lib/utils';

export function Modal({
  open,
  onClose,
  title,
  subtitle,
  children,
  footer,
  size = 'md',
}: {
  open: boolean;
  onClose: () => void;
  title: string;
  subtitle?: string;
  children: React.ReactNode;
  footer?: React.ReactNode;
  size?: 'sm' | 'md' | 'lg' | 'xl';
}) {
  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    document.addEventListener('keydown', onKey);
    document.body.style.overflow = 'hidden';
    return () => {
      document.removeEventListener('keydown', onKey);
      document.body.style.overflow = '';
    };
  }, [open, onClose]);

  if (!open) return null;

  const sizeClasses = {
    sm: 'max-w-sm',
    md: 'max-w-lg',
    lg: 'max-w-2xl',
    xl: 'max-w-4xl',
  }[size];

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center p-4">
      <div
        className="absolute inset-0 bg-nile-950/50 backdrop-blur-[2px] animate-[fadeIn_0.15s_ease-out]"
        onClick={onClose}
        aria-hidden
      />
      <div
        role="dialog"
        aria-modal="true"
        aria-labelledby="modal-title"
        className={cx(
          'relative w-full rounded-2xl bg-white shadow-xl shadow-nile-950/20 max-h-[90vh] flex flex-col dark:bg-nile-900',
          sizeClasses,
        )}
      >
        <div className="flex items-start justify-between gap-4 border-b border-nile-100 px-4 py-4 shrink-0 sm:px-6 dark:border-nile-800">
          <div className="min-w-0">
            <h2 id="modal-title" className="truncate font-display text-lg font-bold text-nile-950 dark:text-sand-50">
              {title}
            </h2>
            {subtitle && <p className="mt-0.5 text-sm text-nile-700/70 dark:text-sand-200/70">{subtitle}</p>}
          </div>
          <button
            onClick={onClose}
            aria-label="إغلاق"
            className="shrink-0 rounded-lg p-1.5 text-nile-700/60 hover:bg-sand-100 hover:text-nile-950 dark:text-sand-200/60 dark:hover:bg-nile-800 dark:hover:text-sand-50"
          >
            <X className="size-5" />
          </button>
        </div>
        <div className="overflow-y-auto px-4 py-5 grow sm:px-6">{children}</div>
        {footer && (
          <div className="flex flex-wrap items-center justify-end gap-2 border-t border-nile-100 px-4 py-4 shrink-0 sm:px-6 dark:border-nile-800">
            {footer}
          </div>
        )}
      </div>
    </div>
  );
}
