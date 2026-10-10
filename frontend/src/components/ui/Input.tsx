import { type InputHTMLAttributes, type SelectHTMLAttributes, type TextareaHTMLAttributes, forwardRef } from 'react';
import { cx } from '../../lib/utils';

const fieldBase =
  'w-full rounded-xl border border-nile-200 bg-white px-3.5 py-2.5 text-sm text-nile-950 placeholder:text-nile-950/35 transition-colors focus:border-nile-500 focus:ring-2 focus:ring-nile-500/15 disabled:bg-sand-100 disabled:cursor-not-allowed dark:border-nile-700 dark:bg-nile-900 dark:text-sand-50 dark:placeholder:text-sand-50/35 dark:disabled:bg-nile-800';

function FieldWrapper({
  label,
  error,
  hint,
  required,
  children,
}: {
  label?: string;
  error?: string;
  hint?: string;
  required?: boolean;
  children: React.ReactNode;
}) {
  return (
    <label className="block">
      {label && (
        <span className="mb-1.5 block text-sm font-medium text-nile-900 dark:text-sand-100">
          {label}
          {required && <span className="text-danger-600 mr-1">*</span>}
        </span>
      )}
      {children}
      {error ? (
        <span className="mt-1 block text-xs font-medium text-danger-600">{error}</span>
      ) : hint ? (
        <span className="mt-1 block text-xs text-nile-700/60 dark:text-sand-200/60">{hint}</span>
      ) : null}
    </label>
  );
}

interface InputProps extends InputHTMLAttributes<HTMLInputElement> {
  label?: string;
  error?: string;
  hint?: string;
  icon?: React.ReactNode;
}

export const Input = forwardRef<HTMLInputElement, InputProps>(
  ({ label, error, hint, required, className, icon, ...props }, ref) => (
    <FieldWrapper label={label} error={error} hint={hint} required={required}>
      <div className="relative">
        {icon && (
          <span className="pointer-events-none absolute inset-y-0 right-3.5 flex items-center text-nile-700/40 [&>svg]:size-4 dark:text-sand-200/40">
            {icon}
          </span>
        )}
        <input
          ref={ref}
          required={required}
          className={cx(
            fieldBase,
            icon ? 'pr-10' : undefined,
            error ? 'border-danger-600 focus:border-danger-600 focus:ring-danger-600/15' : undefined,
            className,
          )}
          {...props}
        />
      </div>
    </FieldWrapper>
  ),
);
Input.displayName = 'Input';

interface TextareaProps extends TextareaHTMLAttributes<HTMLTextAreaElement> {
  label?: string;
  error?: string;
  hint?: string;
}

export const Textarea = forwardRef<HTMLTextAreaElement, TextareaProps>(
  ({ label, error, hint, required, className, ...props }, ref) => (
    <FieldWrapper label={label} error={error} hint={hint} required={required}>
      <textarea
        ref={ref}
        required={required}
        className={cx(fieldBase, 'min-h-24 resize-y', error && 'border-danger-600', className)}
        {...props}
      />
    </FieldWrapper>
  ),
);
Textarea.displayName = 'Textarea';

interface SelectProps extends SelectHTMLAttributes<HTMLSelectElement> {
  label?: string;
  error?: string;
  hint?: string;
  placeholder?: string;
}

export const Select = forwardRef<HTMLSelectElement, SelectProps>(
  ({ label, error, hint, required, placeholder, className, children, ...props }, ref) => (
    <FieldWrapper label={label} error={error} hint={hint} required={required}>
      <select
        ref={ref}
        required={required}
        className={cx(fieldBase, 'appearance-none bg-[url("data:image/svg+xml,%3Csvg xmlns=\'http://www.w3.org/2000/svg\' viewBox=\'0 0 20 20\' fill=\'%23146356\'%3E%3Cpath fill-rule=\'evenodd\' d=\'M5.23 7.21a.75.75 0 011.06.02L10 11.168l3.71-3.938a.75.75 0 111.08 1.04l-4.25 4.5a.75.75 0 01-1.08 0l-4.25-4.5a.75.75 0 01.02-1.06z\' clip-rule=\'evenodd\'/%3E%3C/svg%3E")] bg-no-repeat bg-[left_0.75rem_center]', error && 'border-danger-600', className)}
        {...props}
      >
        {placeholder && <option value="">{placeholder}</option>}
        {children}
      </select>
    </FieldWrapper>
  ),
);
Select.displayName = 'Select';
