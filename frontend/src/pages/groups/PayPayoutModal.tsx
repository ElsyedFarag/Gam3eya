import { useEffect, useState } from 'react';
import { Modal } from '../../components/ui/Modal';
import { Button } from '../../components/ui/Button';
import { Input, Textarea } from '../../components/ui/Input';
import { formatCurrency, fullName } from '../../lib/utils';
import type { Currency, PayPayoutPayload, PayoutResponse } from '../../lib/types';

/**
 * A manager doing the disbursement on the beneficiary's behalf (e.g. the
 * beneficiary hasn't claimed it themselves yet) - credits the exact same
 * in-system wallet RequestVodafoneCashPayoutModal does (see
 * PayoutWalletCredit on the backend), so there's no payment-method or
 * reference-number choice here anymore: it's never an external transfer.
 */
export function PayPayoutModal({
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
  onSubmit: (payload: PayPayoutPayload) => void;
  loading?: boolean;
}) {
  const [payoutDate, setPayoutDate] = useState(new Date().toISOString().slice(0, 10));
  const [notes, setNotes] = useState('');

  useEffect(() => {
    if (open) {
      setPayoutDate(new Date().toISOString().slice(0, 10));
      setNotes('');
    }
  }, [open]);

  if (!payout) return null;

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    onSubmit({ payoutDate, notes: notes || null });
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      title="صرف المستحق"
      subtitle={`الدورة #${payout.cycleNumber} · ${fullName(payout.beneficiaryFirstName, payout.beneficiaryLastName)}`}
      footer={
        <>
          <Button variant="outline" onClick={onClose} disabled={loading}>
            إلغاء
          </Button>
          <Button variant="gold" onClick={handleSubmit} loading={loading}>
            تأكيد الصرف لرصيد المحفظة
          </Button>
        </>
      }
    >
      <form onSubmit={handleSubmit} className="space-y-4">
        <div className="rounded-xl bg-gold-100/60 p-4 text-center dark:bg-gold-600/10">
          <p className="text-xs text-nile-700/60 dark:text-sand-200/60">قيمة المستحق</p>
          <p className="mt-1 font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50">
            {formatCurrency(payout.amount, currency)}
          </p>
        </div>
        <p className="text-xs text-nile-700/50 dark:text-sand-200/50">
          هيتم إضافة هذا المبلغ فورًا إلى رصيد محفظة{' '}
          {fullName(payout.beneficiaryFirstName, payout.beneficiaryLastName) || 'المستفيد'} داخل التطبيق.
        </p>
        <Input label="تاريخ الصرف" type="date" value={payoutDate} onChange={(e) => setPayoutDate(e.target.value)} />
        <Textarea label="ملاحظات (اختياري)" value={notes} onChange={(e) => setNotes(e.target.value)} />
      </form>
    </Modal>
  );
}
