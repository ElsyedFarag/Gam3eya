import type { HTMLAttributes } from 'react';
import { cx, type BadgeTone } from '../../lib/utils';

export function Card({ className, children, ...props }: HTMLAttributes<HTMLDivElement>) {
  return (
    <div
      className={cx('rounded-card bg-white border border-nile-100 shadow-sm shadow-nile-900/[0.03] dark:bg-nile-900 dark:border-nile-800', className)}
      {...props}
    >
      {children}
    </div>
  );
}

export function CardHeader({
  title,
  subtitle,
  action,
  className,
}: {
  title: React.ReactNode;
  subtitle?: React.ReactNode;
  action?: React.ReactNode;
  className?: string;
}) {
  return (
    <div className={cx('flex flex-wrap items-center justify-between gap-3 border-b border-nile-100 px-5 py-4 dark:border-nile-800', className)}>
      <div className="min-w-0 flex-1">
        <h3 className="font-display font-bold text-nile-950 text-base dark:text-sand-50">{title}</h3>
        {subtitle && <p className="text-sm text-nile-700/70 mt-0.5 dark:text-sand-200/70">{subtitle}</p>}
      </div>
      {action && <div className="shrink-0">{action}</div>}
    </div>
  );
}

const toneClasses: Record<BadgeTone, string> = {
  neutral: 'bg-nile-100 text-nile-700 dark:bg-nile-800 dark:text-sand-200',
  success: 'bg-success-100 text-success-600 dark:bg-success-600/20 dark:text-success-100',
  warning: 'bg-warning-100 text-warning-600 dark:bg-warning-600/20 dark:text-warning-100',
  danger: 'bg-danger-100 text-danger-600 dark:bg-danger-600/20 dark:text-danger-100',
  info: 'bg-info-100 text-info-600 dark:bg-info-600/20 dark:text-info-100',
};

export function Badge({
  tone = 'neutral',
  children,
  dot = true,
  className,
}: {
  tone?: BadgeTone;
  children: React.ReactNode;
  dot?: boolean;
  className?: string;
}) {
  return (
    <span
      className={cx(
        'inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-xs font-semibold whitespace-nowrap',
        toneClasses[tone],
        className,
      )}
    >
      {dot && <span className="size-1.5 rounded-full bg-current opacity-70" />}
      {children}
    </span>
  );
}
