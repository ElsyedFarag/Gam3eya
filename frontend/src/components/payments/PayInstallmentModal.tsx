import { useState } from 'react';
import toast from 'react-hot-toast';
import { Banknote, Check, CreditCard, Wallet, X } from 'lucide-react';
import { useIdempotencyKey } from '../../hooks/usePayments';
import { useRequestCashPayment } from '../../hooks/useCashPaymentRequests';
import { useMyWallet, usePayInstallmentFromWallet } from '../../hooks/useWallet';
import { getErrorMessage } from '../../lib/api';
import { cx, formatCurrency, fullName } from '../../lib/utils';
import { Button } from '../ui/Button';
import { Textarea } from '../ui/Input';
import type { InstallmentResponse } from '../../lib/types';

type PaymentMethodChoice = 'wallet' | 'cash';

/**
 * Pays exactly one installment in full, letting the member (or their
 * active guarantor) pick between two self-service methods - by design,
 * only these two: an online-gateway (card) option briefly existed here
 * too, but was removed so every self-service installment payment is
 * either money already sitting in the system (wallet) or a manually
 * confirmed cash handoff (CashPaymentRequest), never a new, unverified
 * external rail introduced mid-payment. Anyone who wants to pay by
 * card/e-wallet still can - by topping up the wallet first on
 * WalletPage (Paymob), then paying from wallet here.
 *
 * - Wallet: immediate, no redirect - the amount is debited from the
 *   member's own Gam3eya wallet balance right here in this modal (see
 *   PayInstallmentFromWalletCommand). Only offered when the wallet
 *   actually covers the remaining amount; see useMyWallet() below.
 *
 * - Cash: does NOT move any money or touch the installment here. It only
 *   creates a CashPaymentRequest in PendingConfirmation, which a
 *   collector/manager must confirm once the cash is actually received
 *   (see RequestCashPaymentCommandHandler for why - self-reported cash
 *   can't be trusted the way a wallet debit can). The installment stays
 *   exactly as it is until then.
 */
export function PayInstallmentModal({
  installment,
  onClose,
}: {
  installment: InstallmentResponse;
  onClose: () => void;
}) {
  const [method, setMethod] = useState<PaymentMethodChoice>('cash');
  const [notes, setNotes] = useState('');
  const [cashRequested, setCashRequested] = useState(false);
  const [walletPaid, setWalletPaid] = useState(false);

  const requestCash = useRequestCashPayment(installment.groupId);
  const payFromWallet = usePayInstallmentFromWallet();
  const { data: wallet } = useMyWallet();

  const walletCoversAmount = (wallet?.balance ?? 0) >= installment.remainingAmount;

  // This modal only ever exists in the tree while paying one specific
  // installment (see the `{payingInstallment && <PayInstallmentModal/>}`
  // pattern at its call sites - a fresh instance mounts per "Pay Now"
  // click), so a key fixed for the component's whole lifetime is exactly
  // "one key per attempt", the correct granularity here.
  const idempotencyKey = useIdempotencyKey(`${installment.id}-${method}`);

  async function handleWalletConfirm() {
    try {
      await payFromWallet.mutateAsync({
        payload: {
          groupId: installment.groupId,
          groupMemberId: installment.groupMemberId,
          amount: installment.remainingAmount,
          allocations: [{ installmentId: installment.id, amount: installment.remainingAmount }],
        },
        idempotencyKey,
      });
      setWalletPaid(true);
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  }

  async function handleCashConfirm() {
    try {
      await requestCash.mutateAsync({
        payload: {
          groupMemberId: installment.groupMemberId,
          amount: installment.remainingAmount,
          notes: notes.trim() || null,
          allocations: [{ installmentId: installment.id, amount: installment.remainingAmount }],
        },
        idempotencyKey,
      });
      setCashRequested(true);
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  }

  if (walletPaid) {
    return (
      <div className="fixed inset-0 z-50 flex items-center justify-center bg-nile-950/40 p-4" onClick={onClose}>
        <div className="w-full max-w-sm rounded-card bg-white dark:bg-nile-900 p-6 text-center shadow-xl" onClick={(e) => e.stopPropagation()}>
          <div className="mx-auto mb-4 flex size-12 items-center justify-center rounded-full bg-success-100 dark:bg-success-600/20 text-success-600 dark:text-success-100">
            <Check className="size-6" />
          </div>
          <h2 className="mb-2 font-display font-bold text-nile-950 dark:text-sand-50">تم الدفع بنجاح</h2>
          <p className="mb-5 text-sm text-nile-700/70 dark:text-sand-200/70">
            تم خصم {formatCurrency(installment.remainingAmount)} من رصيد محفظتك وتسجيله على القسط فورًا.
          </p>
          <Button className="w-full" onClick={onClose}>
            تمام
          </Button>
        </div>
      </div>
    );
  }

  if (cashRequested) {
    return (
      <div className="fixed inset-0 z-50 flex items-center justify-center bg-nile-950/40 p-4" onClick={onClose}>
        <div className="w-full max-w-sm rounded-card bg-white dark:bg-nile-900 p-6 text-center shadow-xl" onClick={(e) => e.stopPropagation()}>
          <div className="mx-auto mb-4 flex size-12 items-center justify-center rounded-full bg-success-100 text-success-600 dark:bg-success-600/20 dark:text-success-100">
            <Check className="size-6" />
          </div>
          <h2 className="mb-2 font-display font-bold text-nile-950 dark:text-sand-50">تم إرسال طلبك</h2>
          <p className="mb-5 text-sm text-nile-700/70 dark:text-sand-200/70">
            طلب دفعتك الكاش بقيمة {formatCurrency(installment.remainingAmount)} بانتظار تأكيد المحصّل أو المدير بعد
            استلام المبلغ فعليًا. هيتحدّث القسط تلقائيًا بمجرد التأكيد.
          </p>
          <Button className="w-full" onClick={onClose}>
            تمام
          </Button>
        </div>
      </div>
    );
  }

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-nile-950/40 p-4" onClick={onClose}>
      <div className="w-full max-w-sm rounded-card bg-white dark:bg-nile-900 p-6 shadow-xl" onClick={(e) => e.stopPropagation()}>
        <div className="mb-4 flex items-center justify-between">
          <div className="flex items-center gap-2.5">
            <div className="flex size-9 items-center justify-center rounded-lg bg-info-100 text-info-600 dark:bg-info-600/20 dark:text-info-100">
              <CreditCard className="size-4.5" />
            </div>
            <h2 className="font-display font-bold text-nile-950 dark:text-sand-50">دفع القسط</h2>
          </div>
          <button onClick={onClose} className="rounded-lg p-1.5 text-nile-700/50 dark:text-sand-200/50 hover:bg-sand-50 dark:hover:bg-nile-800">
            <X className="size-4" />
          </button>
        </div>

        <div className="mb-4 space-y-2 rounded-lg bg-sand-50 dark:bg-nile-950 p-4 text-sm">
          <div className="flex justify-between">
            <span className="text-nile-700/60 dark:text-sand-200/60">الدورة</span>
            <span className="font-medium text-nile-950 dark:text-sand-50">#{installment.cycleNumber}</span>
          </div>
          {(installment.memberFirstName || installment.memberLastName) && (
            <div className="flex justify-between">
              <span className="text-nile-700/60 dark:text-sand-200/60">العضو</span>
              <span className="font-medium text-nile-950 dark:text-sand-50">
                {fullName(installment.memberFirstName, installment.memberLastName)}
              </span>
            </div>
          )}
          <div className="flex justify-between border-t border-nile-100 dark:border-nile-800 pt-2">
            <span className="text-nile-700/60 dark:text-sand-200/60">المبلغ المطلوب سداده</span>
            <span className="font-display text-lg font-extrabold text-nile-950 dark:text-sand-50">
              {formatCurrency(installment.remainingAmount)}
            </span>
          </div>
        </div>

        <div className="mb-4 grid grid-cols-2 gap-2">
          <button
            type="button"
            onClick={() => setMethod('wallet')}
            disabled={!walletCoversAmount}
            className={cx(
              'flex flex-col items-center gap-1.5 rounded-xl border px-2 py-3 text-xs font-medium transition-colors',
              !walletCoversAmount
                ? 'cursor-not-allowed border-nile-100 dark:border-nile-800 text-nile-700/30 dark:text-sand-200/30'
                : method === 'wallet'
                  ? 'border-nile-800 bg-nile-50 dark:bg-nile-800 text-nile-900 dark:text-sand-100'
                  : 'border-nile-200 dark:border-nile-700 text-nile-700/60 dark:text-sand-200/60 hover:bg-sand-50 dark:hover:bg-nile-800',
            )}
          >
            <Wallet className="size-4.5" />
            المحفظة
          </button>
          <button
            type="button"
            onClick={() => setMethod('cash')}
            className={cx(
              'flex flex-col items-center gap-1.5 rounded-xl border px-2 py-3 text-xs font-medium transition-colors',
              method === 'cash'
                ? 'border-nile-800 bg-nile-50 dark:bg-nile-800 text-nile-900 dark:text-sand-100'
                : 'border-nile-200 dark:border-nile-700 text-nile-700/60 dark:text-sand-200/60 hover:bg-sand-50 dark:hover:bg-nile-800',
            )}
          >
            <Banknote className="size-4.5" />
            دفع كاش
          </button>
        </div>

        {method === 'wallet' ? (
          <>
            <p className="mb-4 text-xs text-nile-700/50 dark:text-sand-200/50">
              {walletCoversAmount
                ? `رصيدك الحالي ${formatCurrency(wallet?.balance ?? 0)} - هيتم الخصم فورًا من غير أي تحويل خارجي.`
                : `رصيدك الحالي ${formatCurrency(wallet?.balance ?? 0)} غير كافٍ لسداد هذا القسط.`}
            </p>
            <Button
              className="w-full"
              loading={payFromWallet.isPending}
              disabled={!walletCoversAmount}
              onClick={handleWalletConfirm}
            >
              ادفع {formatCurrency(installment.remainingAmount)} من المحفظة
            </Button>
          </>
        ) : (
          <>
            <Textarea
              label="ملاحظات (اختياري)"
              placeholder="مثال: دفعت للأستاذ محمد يوم الخميس"
              value={notes}
              onChange={(e) => setNotes(e.target.value)}
              className="mb-3 min-h-16"
            />
            <p className="mb-4 text-xs text-nile-700/50 dark:text-sand-200/50">
              هيتسجل طلبك وينتظر تأكيد المحصّل أو المدير بعد استلام المبلغ فعليًا - القسط مش هيتحدث لحد ما يتم
              التأكيد.
            </p>
            <Button className="w-full" loading={requestCash.isPending} onClick={handleCashConfirm}>
              أرسل طلب دفع كاش بقيمة {formatCurrency(installment.remainingAmount)}
            </Button>
          </>
        )}
      </div>
    </div>
  );
}
