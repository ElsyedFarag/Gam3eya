import { Banknote, ShieldCheck } from 'lucide-react';
import { Modal } from '../../components/ui/Modal';
import { Button } from '../../components/ui/Button';
import { formatCurrency } from '../../lib/utils';
import type { Currency, PayoutResponse } from '../../lib/types';

/**
 * The beneficiary's own "استلم مستحقك" flow - fundamentally different
 * from PayPayoutModal even though both act on a Payout: this one is the
 * beneficiary claiming it themselves the moment they confirm (see
 * RequestPayoutCommandHandler on the backend), it doesn't just record
 * that a manager already paid someone. There's nothing to fill in - the
 * amount always lands in the beneficiary's own in-system wallet, so this
 * is a plain confirm, not a form.
 */
export function RequestVodafoneCashPayoutModal({
  open,
  onClose,
  payout,
  currency,
  onSubmit,
  loading,
}: {
  open: boolean;
  onClose: () => void;
  payout: PayoutResponse | null;
  currency: Currency;
  onSubmit: () => void;
  loading?: boolean;
}) {
  if (!payout) return null;

  return (
    <Modal
      open={open}
      onClose={onClose}
      title="استلم مستحقك"
      subtitle={`الدورة #${payout.cycleNumber}`}
      footer={
        <>
          <Button variant="outline" onClick={onClose} disabled={loading}>
            إلغاء
          </Button>
          <Button variant="gold" onClick={onSubmit} loading={loading} icon={<Banknote className="size-4" />}>
            أضف المبلغ لمحفظتي
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        <div className="rounded-xl bg-gold-100/60 p-4 text-center dark:bg-gold-600/10">
          <p className="text-xs text-nile-700/60 dark:text-sand-200/60">المبلغ المستحق لك</p>
          <p className="mt-1 font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50">
            {formatCurrency(payout.amount, currency)}
          </p>
        </div>

        <p className="flex items-start gap-2 text-xs text-nile-700/50 dark:text-sand-200/50">
          <ShieldCheck className="mt-0.5 size-3.5 shrink-0" />
          هيتم إضافة المبلغ فورًا لرصيد محفظتك داخل التطبيق - تقدر بعد كده تسحبه لـ PayPal أو فودافون كاش/أورنج
          كاش أو Instapay من صفحة المحفظة.
        </p>
      </div>
    </Modal>
  );
}
