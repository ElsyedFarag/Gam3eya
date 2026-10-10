import { ArrowDownToLine, ArrowUpFromLine, Wallet as WalletIcon } from 'lucide-react';
import { Card } from '../ui/Card';
import { Button } from '../ui/Button';
import { ErrorState } from '../ui/Feedback';
import type { MyWallet } from '../../lib/types';
import { formatMoney } from './walletFormat';

interface WalletSummaryProps {
  wallet: MyWallet | undefined;
  loading: boolean;
  errorMessage?: string;
  onRetry: () => void;
  onTopUp: () => void;
  onWithdraw: () => void;
}

/**
 * Total = available + reserved. "Reserved" is money in the member's Pending
 * withdrawal requests: it has already left the spendable balance (so it can't
 * be requested twice) but hasn't been paid out yet, and comes straight back if
 * an admin rejects the request. Every number here comes from GET /wallet -
 * nothing is computed from local state.
 */
export function WalletSummary({ wallet, loading, errorMessage, onRetry, onTopUp, onWithdraw }: WalletSummaryProps) {
  if (errorMessage) {
    return (
      <Card>
        <ErrorState message={errorMessage} onRetry={onRetry} />
      </Card>
    );
  }

  const currency = wallet?.currency ?? 'EGP';
  const total = wallet?.totalBalance ?? 0;
  const available = wallet?.balance ?? 0;
  const reserved = wallet?.reservedBalance ?? 0;
  const pendingCount = wallet?.pendingWithdrawalsCount ?? 0;
  const availableShare = total > 0 ? Math.round((available / total) * 100) : 0;
  const show = (value: number) => (loading ? '...' : formatMoney(value));

  const lifetime = [
    { label: 'إجمالي الشحن', value: wallet?.totals.topUps ?? 0 },
    { label: 'مستحقات مستلمة', value: wallet?.totals.payoutCredits ?? 0 },
    { label: 'أقساط مدفوعة من المحفظة', value: wallet?.totals.installmentPayments ?? 0 },
    { label: 'إجمالي المسحوب', value: wallet?.totals.withdrawn ?? 0 },
  ];

  return (
    <Card>
      <div className="flex flex-wrap items-start justify-between gap-4 p-5">
        <div className="flex items-center gap-3">
          <span className="flex size-12 items-center justify-center rounded-full bg-nile-800 text-white">
            <WalletIcon className="size-5" />
          </span>
          <div>
            <p className="text-xs text-nile-700/60 dark:text-sand-200/60">إجمالي رصيدك</p>
            <p className="font-display text-3xl font-extrabold text-nile-950 dark:text-sand-50">
              {show(total)}
              <span className="mr-1 text-sm font-medium text-nile-700/60 dark:text-sand-200/60">{currency}</span>
            </p>
          </div>
        </div>
        <div className="flex gap-2">
          <Button
            variant="outline"
            icon={<ArrowUpFromLine className="size-3.5" />}
            onClick={onWithdraw}
            disabled={loading || available <= 0}
          >
            سحب
          </Button>
          <Button icon={<ArrowDownToLine className="size-3.5" />} onClick={onTopUp}>
            شحن الرصيد
          </Button>
        </div>
      </div>

      {/* Available vs reserved share of the total */}
      <div className="px-5">
        <div
          role="img"
          aria-label={`المتاح ${availableShare}% والمحجوز ${total > 0 ? 100 - availableShare : 0}% من إجمالي الرصيد`}
          className="flex h-2 overflow-hidden rounded-full bg-nile-100 dark:bg-nile-800"
        >
          {total > 0 && (
            <>
              <div className="bg-success-600" style={{ width: `${availableShare}%` }} />
              <div className="bg-gold-600" style={{ width: `${100 - availableShare}%` }} />
            </>
          )}
        </div>
      </div>

      <div className="grid gap-3 p-5 sm:grid-cols-2">
        <div className="rounded-xl border border-nile-100 p-4 dark:border-nile-800">
          <p className="flex items-center gap-2 text-xs font-medium text-nile-700/70 dark:text-sand-200/70">
            <span className="size-2 rounded-full bg-success-600" />
            الرصيد المتاح
          </p>
          <p className="mt-1 font-display text-xl font-bold text-nile-950 dark:text-sand-50">
            {show(available)} <span className="text-xs font-medium text-nile-700/60 dark:text-sand-200/60">{currency}</span>
          </p>
          <p className="mt-1 text-xs text-nile-700/60 dark:text-sand-200/60">تقدر تدفع بيه أقساطك أو تسحبه.</p>
        </div>

        <div className="rounded-xl border border-nile-100 p-4 dark:border-nile-800">
          <p className="flex items-center gap-2 text-xs font-medium text-nile-700/70 dark:text-sand-200/70">
            <span className="size-2 rounded-full bg-gold-600" />
            الرصيد المحجوز
          </p>
          <p className="mt-1 font-display text-xl font-bold text-nile-950 dark:text-sand-50">
            {show(reserved)} <span className="text-xs font-medium text-nile-700/60 dark:text-sand-200/60">{currency}</span>
          </p>
          <p className="mt-1 text-xs text-nile-700/60 dark:text-sand-200/60">
            {pendingCount > 0
              ? `${pendingCount.toLocaleString('ar-EG')} طلب سحب قيد المراجعة - يرجع لرصيدك المتاح لو اترفض.`
              : 'مفيش طلبات سحب قيد المراجعة.'}
          </p>
        </div>
      </div>

      <dl className="grid grid-cols-2 gap-px overflow-hidden rounded-b-card border-t border-nile-100 bg-nile-100 dark:border-nile-800 dark:bg-nile-800 lg:grid-cols-4">
        {lifetime.map((item) => (
          <div key={item.label} className="bg-white px-5 py-3 dark:bg-nile-900">
            <dt className="text-xs text-nile-700/60 dark:text-sand-200/60">{item.label}</dt>
            <dd className="mt-0.5 text-sm font-semibold text-nile-950 dark:text-sand-50">{show(item.value)}</dd>
          </div>
        ))}
      </dl>
    </Card>
  );
}
