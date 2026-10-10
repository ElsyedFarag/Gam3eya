import { type ButtonHTMLAttributes, forwardRef } from 'react';
import { Loader2 } from 'lucide-react';
import { cx } from '../../lib/utils';

type Variant = 'primary' | 'secondary' | 'outline' | 'ghost' | 'danger' | 'gold';
type Size = 'sm' | 'md' | 'lg';

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: Variant;
  size?: Size;
  loading?: boolean;
  icon?: React.ReactNode;
}

const variantClasses: Record<Variant, string> = {
  primary: 'bg-nile-800 text-white hover:bg-nile-900 active:bg-nile-950 shadow-sm shadow-nile-900/10',
  secondary: 'bg-nile-100 text-nile-900 hover:bg-nile-200 dark:bg-nile-800 dark:text-sand-100 dark:hover:bg-nile-700',
  outline: 'border border-nile-200 text-nile-800 hover:bg-nile-50 bg-white dark:border-nile-700 dark:text-sand-100 dark:bg-nile-900 dark:hover:bg-nile-800',
  ghost: 'text-nile-800 hover:bg-nile-50 dark:text-sand-100 dark:hover:bg-nile-800',
  danger: 'bg-danger-600 text-white hover:bg-red-800',
  gold: 'bg-gold-600 text-white hover:bg-gold-700 shadow-sm shadow-gold-600/20',
};

const sizeClasses: Record<Size, string> = {
  sm: 'text-sm px-3 py-1.5 gap-1.5 rounded-lg',
  md: 'text-sm px-4 py-2.5 gap-2 rounded-xl',
  lg: 'text-base px-5 py-3 gap-2 rounded-xl',
};

export const Button = forwardRef<HTMLButtonElement, ButtonProps>(
  ({ variant = 'primary', size = 'md', loading, icon, className, children, disabled, ...props }, ref) => {
    return (
      <button
        ref={ref}
        disabled={disabled || loading}
        className={cx(
          'inline-flex items-center justify-center font-medium transition-colors duration-150 disabled:opacity-50 disabled:cursor-not-allowed',
          variantClasses[variant],
          sizeClasses[size],
          className,
        )}
        {...props}
      >
        {loading ? <Loader2 className="size-4 animate-spin" /> : icon}
        {children}
      </button>
    );
  },
);
Button.displayName = 'Button';
