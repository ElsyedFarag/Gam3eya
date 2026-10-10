import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { ArrowLeft } from 'lucide-react';
import toast from 'react-hot-toast';
import { Button } from '../ui/Button';
import { Input } from '../ui/Input';
import { Modal } from '../ui/Modal';
import { Spinner } from '../ui/Feedback';
import { pendingTopUp, useInitiateTopUp, useWalletTopUpMethods } from '../../hooks/useWallet';
import { useIdempotencyKey } from '../../hooks/usePayments';
import { getErrorMessage } from '../../lib/api';
import type { WalletTopUpFlow, WalletTopUpMethod } from '../../lib/types';
import { TopUpMethodPicker } from './TopUpMethodPicker';
import { formatMoney } from './walletFormat';

const QUICK_TOP_UP_AMOUNTS = [100, 200, 500, 1000];
const FORM_ID = 'wallet-top-up-form';

/** Flows that continue on their own in-app screen instead of Paymob's hosted page. */
const IN_APP_TOP_UP_PATHS: Partial<Record<WalletTopUpFlow, string>> = {
  InstaPayTransfer: '/wallet/instapay',
  MobileWalletSms: '/wallet/mobile-wallet',
  FawryReference: '/wallet/fawry',
};

export function TopUpModal({ onClose }: { onClose: () => void }) {
  const [amount, setAmount] = useState('');
  const { data: methodOptions, isLoading: methodsLoading, isError: methodsFailed } = useWalletTopUpMethods();
  // If the list can't be loaded, fall back to plain card checkout - the
  // server still treats a request without a method as Card.
  const options = methodsFailed ? [{ method: 'Card' as const, isDeferred: false, flow: 'PaymobCheckout' as const }] : (methodOptions ?? []);
  // Nothing is preselected: like a hosted checkout, the member picks a
  // method explicitly and the button stays disabled until they do. (Only
  // when card is the sole option is there nothing to choose, so it is used.)
  const [pickedMethod, setPickedMethod] = useState<WalletTopUpMethod | null>(null);
  const method =
    pickedMethod && options.some((o) => o.method === pickedMethod)
      ? pickedMethod
      : options.length === 1
        ? options[0].method
        : null;
  const selectedOption = options.find((o) => o.method === method);
  const isDeferred = selectedOption?.isDeferred ?? false;
  const flow = selectedOption?.flow;

  const navigate = useNavigate();
  const initiateTopUp = useInitiateTopUp();
  // Stable for as long as the amount + method are: a double-click replays
  // the same top-up instead of opening two checkouts, while editing either
  // and retrying is a genuinely new request (same key + different body
  // would be a 409 server-side).
  const idempotencyKey = useIdempotencyKey(`${amount}|${method}`);

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    const value = Number(amount);
    if (!value || value <= 0) {
      toast.error('من فضلك أدخل قيمة صحيحة');
      return;
    }
    if (!method) {
      toast.error('اختار وسيلة الدفع');
      return;
    }

    initiateTopUp.mutate(
      { amount: value, method, idempotencyKey },
      {
        onSuccess: (result) => {
          // Manual InstaPay has no hosted checkout: continue on the in-app
          // transfer + reference-number screen instead.
          const inAppPath = IN_APP_TOP_UP_PATHS[result.flow];
          if (inAppPath) {
            onClose();
            navigate(`${inAppPath}/${result.transactionId}`);
            return;
          }
          if (!result.checkoutUrl) {
            toast.error('تعذر بدء عملية الدفع. حاول مرة تانية.');
            return;
          }
          // Remembered across the trip to Paymob and back (see WalletPage's
          // verification effect) - never used to change the balance.
          pendingTopUp.save(result.transactionId);
          // Full-page redirect, not a new tab - the user completes payment
          // on Paymob's own hosted page (for Fawry it shows the payment
          // reference), then Paymob redirects back per
          // Paymob:RedirectionUrl where it supports that; the wallet itself
          // is only actually credited later, once its webhook confirms
          // success (see HandlePaymobWebhookCommand), not at this redirect.
          window.location.href = result.checkoutUrl;
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <Modal
      open
      onClose={onClose}
      title="شحن رصيد المحفظة"
      footer={
        <Button
          type="submit"
          form={FORM_ID}
          className="w-full"
          loading={initiateTopUp.isPending}
          disabled={!method}
          icon={<ArrowLeft className="size-4" />}
        >
          {!method ? 'اختر وسيلة الدفع' : flow === 'MobileWalletSms' ? 'متابعة' : isDeferred || flow === 'FawryReference' ? 'الحصول على كود الدفع' : 'متابعة للدفع'}
        </Button>
      }
    >
      <form id={FORM_ID} onSubmit={handleSubmit} className="space-y-5">
        <div className="space-y-2">
          <Input
            label="القيمة"
            type="number"
            min={1}
            value={amount}
            onChange={(e) => setAmount(e.target.value)}
            required
          />
          <div className="flex flex-wrap gap-2">
            {QUICK_TOP_UP_AMOUNTS.map((quick) => (
              <button
                key={quick}
                type="button"
                onClick={() => setAmount(String(quick))}
                className="rounded-full border border-nile-200 px-3 py-1 text-xs font-medium text-nile-800 hover:bg-nile-50 dark:border-nile-700 dark:text-sand-100 dark:hover:bg-nile-800"
              >
                {formatMoney(quick)}
              </button>
            ))}
          </div>
        </div>

        <div className="space-y-3">
          <p className="text-sm font-semibold text-nile-950 dark:text-sand-50">يرجى اختيار وسيلة الدفع</p>
          {methodsLoading ? (
            <Spinner />
          ) : options.length === 0 ? (
            <p className="rounded-lg bg-gold-50 px-3 py-2 text-sm text-nile-900 dark:bg-gold-600/10 dark:text-sand-100">
              لا توجد وسائل دفع متاحة حاليًا. حاول مرة تانية بعد شوية.
            </p>
          ) : (
            <TopUpMethodPicker options={options} value={method} onChange={setPickedMethod} />
          )}
        </div>

        <p className="text-xs text-nile-700/70 dark:text-sand-200/70">
          {flow === 'InstaPayTransfer'
            ? 'هتحوّل المبلغ من تطبيق إنستاباي، وبعدين تكتب الرقم المرجعي للتحويل. بنراجع التحويل ونضيف الرصيد.'
            : flow === 'MobileWalletSms'
            ? 'هتكتب رقم محفظتك (فودافون كاش / أورنج كاش / اتصالات كاش) وبنبعتلك رسالة قصيرة برابط الدفع. الرصيد بيتضاف تلقائيًا بعد ما تدفع.'
            : flow === 'FawryReference'
            ? 'هتاخد كود مرجعي تدفعه في أي فرع أو ماكينة فوري أو من تطبيق فوري، والرصيد بيتضاف تلقائيًا بعد ما تدفع (ممكن ياخد وقت).'
            : isDeferred
            ? 'هتاخد كود دفع من صفحة الدفع الآمنة. ادفعه في أي فرع أو ماكينة فوري، والرصيد بيتضاف تلقائيًا بعد ما تدفع (ممكن ياخد وقت).'
            : 'هيتم تحويلك لصفحة الدفع الآمنة لإتمام العملية. الرصيد بيتضاف تلقائيًا أول ما الدفع يتأكد.'}
        </p>
      </form>
    </Modal>
  );
}
