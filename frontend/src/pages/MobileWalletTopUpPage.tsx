import { useEffect, useRef, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { useQueryClient } from '@tanstack/react-query';
import toast from 'react-hot-toast';
import { ExternalLink, MessageSquareText, Smartphone, X } from 'lucide-react';
import { Card } from '../components/ui/Card';
import { Button } from '../components/ui/Button';
import { Input } from '../components/ui/Input';
import { ErrorState, Spinner } from '../components/ui/Feedback';
import { TopUpResultCard } from '../components/wallet/TopUpResultCard';
import { useNativeTopUp, useStartMobileWalletPayment } from '../hooks/useWallet';
import { getErrorMessage } from '../lib/api';
import { formatMoney, maskMobile, normalizeEgyptianMobile } from '../components/wallet/walletFormat';
import type { NativeTopUp } from '../lib/types';

/**
 * "Pay by SMS with your wallet number" (Vodafone Cash / Orange Cash / e& Cash / WE Pay).
 * The member types their wallet number; the server opens a Paymob wallet payment and the wallet
 * provider texts them a payment link. Nothing on this page changes the balance: the wallet is
 * credited server-side by Paymob's HMAC-verified webhook, and this page only shows the status the
 * API reports (it re-checks by itself while waiting).
 */
export default function MobileWalletTopUpPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { data, isLoading, isError, error, refetch } = useNativeTopUp(id);
  // What the member just did on this screen (the number is never stored, so a reload can't show it).
  const [sent, setSent] = useState<{ phone: string; redirectUrl: string | null } | null>(null);

  const previousStage = useRef<string | undefined>(undefined);
  useEffect(() => {
    if (data && previousStage.current !== undefined && previousStage.current !== 'Completed' && data.stage === 'Completed') {
      toast.success('تم شحن المحفظة بنجاح');
      queryClient.invalidateQueries({ queryKey: ['wallet', 'me'] });
    }
    previousStage.current = data?.stage;
  }, [data, queryClient]);

  const backToWallet = () => navigate('/wallet');

  if (isLoading) return <Spinner />;

  if (isError || !data || data.method !== 'MobileWallet') {
    return (
      <div className="mx-auto max-w-md">
        <Card>
          <ErrorState message={isError ? getErrorMessage(error) : 'طلب الشحن غير موجود.'} onRetry={refetch} />
        </Card>
      </div>
    );
  }

  if (data.stage === 'Completed' || data.stage === 'Failed') {
    return (
      <div className="mx-auto max-w-md">
        <TopUpResultCard kind={data.stage} amount={data.amount} reason={data.failureReason} onBack={backToWallet} />
      </div>
    );
  }

  if (data.stage === 'AwaitingStart' && !sent) {
    return <PhoneStep topUp={data} onClose={backToWallet} onSent={setSent} />;
  }

  return <WaitingStep topUp={data} sent={sent} onBack={backToWallet} />;
}

function PhoneStep({
  topUp,
  onClose,
  onSent,
}: {
  topUp: NativeTopUp;
  onClose: () => void;
  onSent: (sent: { phone: string; redirectUrl: string | null }) => void;
}) {
  const [phone, setPhone] = useState('');
  const start = useStartMobileWalletPayment();
  const normalized = normalizeEgyptianMobile(phone);

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!normalized) {
      toast.error('اكتب رقم محفظة صحيح (010 / 011 / 012 / 015)');
      return;
    }
    start.mutate(
      { transactionId: topUp.transactionId, phoneNumber: normalized },
      {
        onSuccess: (result) => {
          toast.success('تم إرسال الرسالة القصيرة');
          onSent({ phone: normalized, redirectUrl: result.redirectUrl });
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <div className="mx-auto max-w-md space-y-4">
      <Card className="overflow-hidden">
        <div className="relative flex justify-center bg-nile-50 py-8 dark:bg-nile-800/60">
          <button
            type="button"
            aria-label="إغلاق"
            onClick={onClose}
            className="absolute right-4 top-4 rounded-full p-1.5 text-nile-700/70 hover:bg-nile-100 dark:text-sand-200/70 dark:hover:bg-nile-700"
          >
            <X className="size-5" />
          </button>
          <span className="flex size-24 items-center justify-center rounded-full bg-white shadow-md dark:bg-nile-900">
            <Smartphone className="size-10 text-nile-700 dark:text-gold-600" />
          </span>
        </div>

        <form onSubmit={handleSubmit} className="space-y-5 p-6 text-center">
          <div className="space-y-2">
            <h1 className="font-display text-lg font-bold text-nile-950 dark:text-sand-50">إدفع عبر رسالة قصيرة برقم محفظتك</h1>
            <p className="text-sm leading-7 text-nile-700/70 dark:text-sand-200/70">
              أدخل رقم هاتفك لاستلام رسالة قصيرة بها رابط للدفع عن طريق استخدام تطبيق محفظتك.
            </p>
          </div>

          <p className="rounded-xl bg-nile-50 px-4 py-2 text-sm dark:bg-nile-800/60">
            المبلغ: <strong>{formatMoney(topUp.amount)} جنيه</strong>
          </p>

          <Input
            label="رقم المحفظة"
            type="tel"
            dir="ltr"
            inputMode="numeric"
            autoComplete="tel"
            placeholder="01xxxxxxxxx"
            value={phone}
            onChange={(e) => setPhone(e.target.value)}
            required
          />

          <Button type="submit" size="lg" className="w-full" loading={start.isPending} disabled={!normalized}>
            إرسل رسالة قصيرة
          </Button>
        </form>
      </Card>
    </div>
  );
}

function WaitingStep({
  topUp,
  sent,
  onBack,
}: {
  topUp: NativeTopUp;
  sent: { phone: string; redirectUrl: string | null } | null;
  onBack: () => void;
}) {
  return (
    <div className="mx-auto max-w-md">
      <Card className="space-y-5 p-6 text-center">
        <span className="mx-auto flex size-14 items-center justify-center rounded-full bg-gold-50 text-gold-700 dark:bg-gold-600/10 dark:text-gold-600">
          <MessageSquareText className="size-7" />
        </span>

        <div className="space-y-1.5">
          <h1 className="font-display text-lg font-bold text-nile-950 dark:text-sand-50">بنستنى دفعك</h1>
          <p className="text-sm leading-7 text-nile-700/80 dark:text-sand-200/80">
            {sent
              ? `بعتنا رسالة قصيرة برابط الدفع للرقم ${maskMobile(sent.phone)}.`
              : 'بعتنا رسالة قصيرة برابط الدفع لمحفظتك.'}{' '}
            افتح الرسالة وكمّل دفع {formatMoney(topUp.amount)} جنيه من تطبيق محفظتك.
          </p>
        </div>

        {sent?.redirectUrl && (
          <a
            href={sent.redirectUrl}
            target="_blank"
            rel="noopener noreferrer"
            className="inline-flex w-full items-center justify-center gap-2 rounded-xl bg-nile-800 px-5 py-3 text-base font-medium text-white shadow-sm transition-colors hover:bg-nile-900 dark:bg-gold-600 dark:text-nile-950 dark:hover:bg-gold-700"
          >
            <ExternalLink className="size-4" />
            افتح صفحة إتمام الدفع
          </a>
        )}

        <p className="flex items-center justify-center gap-2 text-xs text-nile-700/60 dark:text-sand-200/60">
          <span className="size-3 animate-spin rounded-full border-2 border-current border-t-transparent" />
          الرصيد بيتضاف تلقائيًا أول ما الدفع يتأكد، والصفحة بتتحدث لوحدها.
        </p>

        <Button variant="outline" onClick={onBack}>
          الرجوع للمحفظة
        </Button>
      </Card>
    </div>
  );
}
