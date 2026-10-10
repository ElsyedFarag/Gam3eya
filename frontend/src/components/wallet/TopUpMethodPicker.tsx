import { Check } from 'lucide-react';
import { cx } from '../../lib/utils';
import type { WalletTopUpMethod, WalletTopUpMethodOption } from '../../lib/types';
import { PaymentLogo, type PaymentLogoId } from './PaymentLogo';

interface MethodMeta {
  label: string;
  logos: { id: PaymentLogoId; label: string }[];
  /** Shown as a small "أساسية" (primary) badge on the card. */
  primary?: boolean;
}

const topUpMethodMeta: Record<WalletTopUpMethod, MethodMeta> = {
  Card: {
    label: 'بطاقة بنكية',
    primary: true,
    logos: [
      { id: 'meeza', label: 'ميزة' },
      { id: 'mastercard', label: 'Mastercard' },
      { id: 'visa', label: 'Visa' },
    ],
  },
  MobileWallet: {
    label: 'محفظة موبايل (فودافون كاش / أورنج كاش / اتصالات كاش)',
    logos: [
      { id: 'etisalat-cash', label: 'اتصالات كاش' },
      { id: 'orange-cash', label: 'أورنج كاش' },
      { id: 'vodafone-cash', label: 'فودافون كاش' },
    ],
  },
  InstaPay: { label: 'إنستاباي', logos: [{ id: 'instapay', label: 'InstaPay' }] },
  Fawry: { label: 'فوري', logos: [{ id: 'fawry', label: 'فوري' }] },
};

interface TopUpMethodPickerProps {
  options: WalletTopUpMethodOption[];
  value: WalletTopUpMethod | null;
  onChange: (method: WalletTopUpMethod) => void;
}

/**
 * One full-width card per payment method the server offers: a radio on the
 * start side, the method's logos next to it, and an "أساسية" badge on the
 * default one - the same picker layout as Paymob-style hosted checkouts.
 */
export function TopUpMethodPicker({ options, value, onChange }: TopUpMethodPickerProps) {
  return (
    <div role="radiogroup" aria-label="وسيلة الدفع" className="space-y-3">
      {options.map(({ method }) => {
        const { label, logos, primary } = topUpMethodMeta[method];
        const selected = method === value;

        return (
          <button
            key={method}
            type="button"
            role="radio"
            aria-checked={selected}
            aria-label={label}
            onClick={() => onChange(method)}
            className={cx(
              'relative flex min-h-[4.5rem] w-full items-center gap-4 rounded-2xl border-2 px-4 py-4 text-right transition-colors',
              selected
                ? 'border-nile-700 bg-nile-50 dark:border-gold-600 dark:bg-nile-800'
                : 'border-nile-100 bg-white hover:border-nile-300 dark:border-nile-800 dark:bg-nile-900 dark:hover:border-nile-600',
            )}
          >
            <span
              aria-hidden
              className={cx(
                'flex size-6 shrink-0 items-center justify-center rounded-full border-2',
                selected
                  ? 'border-nile-700 bg-nile-700 text-white dark:border-gold-600 dark:bg-gold-600 dark:text-nile-950'
                  : 'border-nile-200 dark:border-nile-600',
              )}
            >
              {selected && <Check className="size-3.5" strokeWidth={3} />}
            </span>

            <span className="flex flex-1 flex-wrap items-center gap-2.5">
              {logos.map((logo) => (
                <PaymentLogo key={logo.id} id={logo.id} label={logo.label} />
              ))}
            </span>

            {primary && (
              <span className="absolute -top-2.5 left-4 rounded-md bg-nile-700 px-2 py-0.5 text-[11px] font-bold text-white dark:bg-gold-600 dark:text-nile-950">
                أساسية
              </span>
            )}
          </button>
        );
      })}
    </div>
  );
}
