import { useEffect, useRef, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { useQueryClient } from '@tanstack/react-query';
import toast from 'react-hot-toast';
import { ArrowLeft, ArrowRight, Banknote, Check, CheckCircle2, Clock, Copy, ExternalLink, Info, XCircle } from 'lucide-react';
import { Card } from '../components/ui/Card';
import { Button } from '../components/ui/Button';
import { Input } from '../components/ui/Input';
import { ErrorState, Spinner } from '../components/ui/Feedback';
import { useInstaPayTopUp, useSubmitInstaPayReference } from '../hooks/useWallet';
import { getErrorMessage } from '../lib/api';
import { cx } from '../lib/utils';
import { formatMoney, normalizeInstaPayReference } from '../components/wallet/walletFormat';
import type { InstaPayTopUp } from '../lib/types';

/**
 * Manual InstaPay top-up, in two steps:
 *   1. transfer the exact amount to the receiver (pay button / copy the address)
 *   2. type the transfer's reference number -> an admin verifies it -> credited
 * Nothing on this page changes the balance: submitting a reference only moves
 * the request to "under review"; the wallet is credited server-side when an
 * admin approves it, and this page just reflects the status the API reports.
 */
export default function InstaPayTopUpPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { data, isLoading, isError, error, refetch } = useInstaPayTopUp(id);
  const [step, setStep] = useState<1 | 2>(1);

  // Tell the member (once) when a request they were waiting on gets credited.
  const previousStatus = useRef<string | undefined>(undefined);
  useEffect(() => {
    if (data && previousStatus.current === 'UnderReview' && data.status === 'Completed') {
      toast.success('تم شحن المحفظة بنجاح');
      queryClient.invalidateQueries({ queryKey: ['wallet', 'me'] });
    }
    previousStatus.current = data?.status;
  }, [data, queryClient]);

  const backToWallet = () => navigate('/wallet');

  return (
    <div className="mx-auto max-w-xl space-y-4">
      <div className="flex items-center gap-3">
        <span className="h-9 w-1.5 rounded-full bg-nile-700 dark:bg-gold-600" />
        <div>
          <h1 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">إتمام الدفع عبر Instapay</h1>
          <p className="mt-0.5 flex items-center gap-1.5 text-sm text-nile-700/70 dark:text-sand-200/70">
            <Info className="size-4 text-success-600" />
            بيتضاف المبلغ لرصيدك بعد ما نتأكد من وصول التحويل.
          </p>
        </div>
      </div>

      {isLoading ? (
        <Spinner />
      ) : isError || !data ? (
        <Card>
          <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
        </Card>
      ) : data.status === 'Pending' ? (
        <>
          <Stepper step={step} />
          {step === 1 ? (
            <TransferStep topUp={data} onContinue={() => setStep(2)} />
          ) : (
            <ConfirmStep topUp={data} onBack={() => setStep(1)} />
          )}
        </>
      ) : (
        <StatusCard topUp={data} onBack={backToWallet} />
      )}
    </div>
  );
}

function Stepper({ step }: { step: 1 | 2 }) {
  const steps = [
    { n: 1, label: 'التحويل' },
    { n: 2, label: 'تأكيد العملية' },
  ];

  return (
    <Card className="p-4">
      <ol className="flex items-center gap-3 rounded-full border border-nile-100 bg-nile-50/50 px-4 py-3 dark:border-nile-800 dark:bg-nile-800/40">
        {steps.map(({ n, label }, index) => {
          const active = step === n;
          const done = step > n;
          return (
            <li key={n} className="flex flex-1 items-center gap-3 last:flex-none">
              <span
                aria-current={active ? 'step' : undefined}
                className={cx(
                  'flex size-9 shrink-0 items-center justify-center rounded-full text-sm font-bold',
                  active || done
                    ? 'bg-nile-700 text-white dark:bg-gold-600 dark:text-nile-950'
                    : 'bg-nile-100 text-nile-700/70 dark:bg-nile-800 dark:text-sand-200/70',
                )}
              >
                {done ? <Check className="size-4" /> : n}
              </span>
              <span className={cx('text-sm font-semibold', active ? 'text-nile-950 dark:text-sand-50' : 'text-nile-700/60 dark:text-sand-200/60')}>
                {label}
              </span>
              {index < steps.length - 1 && <span className="h-px flex-1 bg-nile-200 dark:bg-nile-700" />}
            </li>
          );
        })}
      </ol>
    </Card>
  );
}

function TransferStep({ topUp, onContinue }: { topUp: InstaPayTopUp; onContinue: () => void }) {
  const { receiver } = topUp;

  async function copyAddress() {
    try {
      await navigator.clipboard.writeText(receiver.address);
      toast.success('تم نسخ عنوان إنستاباي');
    } catch {
      toast.error('تعذر النسخ، انسخه يدويًا');
    }
  }

  return (
    <Card className="space-y-4 p-5">
      <h2 className="font-display text-lg font-bold text-nile-950 dark:text-sand-50">الخطوة 1: حوّل المبلغ بالجنيه المصري</h2>

      <div className="flex items-center gap-4 rounded-2xl border border-nile-100 bg-nile-50/40 p-4 dark:border-nile-800 dark:bg-nile-800/40">
        <span className="flex size-12 shrink-0 items-center justify-center rounded-xl bg-success-100 text-success-600 dark:bg-success-600/20">
          <Banknote className="size-6" />
        </span>
        <div>
          <p className="text-sm text-nile-700/70 dark:text-sand-200/70">المبلغ المطلوب تحويله</p>
          <p className="font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50">
            {formatMoney(topUp.amount)} <span className="text-base font-bold">جنيه</span>
          </p>
        </div>
      </div>

      <div className="space-y-2 rounded-2xl border border-nile-100 p-4 text-sm dark:border-nile-800">
        {receiver.name && (
          <p>
            <span className="text-nile-700/70 dark:text-sand-200/70">اسم المستلم: </span>
            <span className="font-semibold text-nile-950 dark:text-sand-50">{receiver.name}</span>
          </p>
        )}
        <div className="flex items-center justify-between gap-3">
          <p className="min-w-0">
            <span className="text-nile-700/70 dark:text-sand-200/70">عنوان إنستاباي: </span>
            <bdi dir="ltr" className="break-all font-semibold text-nile-950 dark:text-sand-50">{receiver.address}</bdi>
          </p>
          <Button variant="outline" size="sm" icon={<Copy className="size-3.5" />} onClick={copyAddress}>
            نسخ
          </Button>
        </div>
      </div>

      <div className="rounded-2xl border border-nile-100 border-r-4 border-r-success-600 p-4 text-sm leading-7 text-nile-900 dark:border-nile-800 dark:border-r-success-600 dark:text-sand-100">
        <p>
          قم بتحويل المبلغ {receiver.payUrl ? 'عبر الضغط على زر الدفع' : 'من تطبيق إنستاباي إلى العنوان أعلاه'}.
        </p>
        <p>حوّل المبلغ المطلوب <strong>بالظبط</strong>، وبعد التحويل قم بكتابة الرقم المرجعي للمعاملة ليتم مراجعته وإضافة المبلغ لرصيدك.</p>
      </div>

      <div className="flex flex-col-reverse gap-3 border-t border-nile-100 pt-4 sm:flex-row dark:border-nile-800">
        <Button variant="outline" size="lg" className="flex-1" icon={<ArrowLeft className="size-4" />} onClick={onContinue}>
          تأكيد العملية
        </Button>
        {receiver.payUrl && (
          <a
            href={receiver.payUrl}
            target="_blank"
            rel="noopener noreferrer"
            className="inline-flex flex-[1.4] items-center justify-center gap-2 rounded-xl bg-nile-800 px-5 py-3 text-base font-medium text-white shadow-sm transition-colors hover:bg-nile-900 dark:bg-gold-600 dark:text-nile-950 dark:hover:bg-gold-700"
          >
            <ExternalLink className="size-4" />
            اضغط هنا للدفع
          </a>
        )}
      </div>
    </Card>
  );
}

function ConfirmStep({ topUp, onBack }: { topUp: InstaPayTopUp; onBack: () => void }) {
  const [reference, setReference] = useState('');
  const submit = useSubmitInstaPayReference();
  const valid = normalizeInstaPayReference(reference) !== null;

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!valid) {
      toast.error('اكتب الرقم المرجعي زي ما هو ظاهر في إيصال التحويل');
      return;
    }
    submit.mutate(
      { transactionId: topUp.transactionId, referenceNumber: reference },
      {
        onSuccess: () => toast.success('تم استلام الرقم المرجعي وجاري المراجعة'),
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <Card className="p-5">
      <form onSubmit={handleSubmit} className="space-y-4">
        <h2 className="font-display text-lg font-bold text-nile-950 dark:text-sand-50">الخطوة 2: أكّد العملية</h2>
        <p className="text-sm text-nile-700/80 dark:text-sand-200/80">
          بعد ما تحوّل {formatMoney(topUp.amount)} جنيه، هتلاقي <strong>الرقم المرجعي</strong> (Reference Number) في إيصال التحويل داخل تطبيق إنستاباي. اكتبه هنا.
        </p>
        <Input
          label="الرقم المرجعي للتحويل"
          dir="ltr"
          inputMode="text"
          autoComplete="off"
          placeholder="123456789012"
          value={reference}
          onChange={(e) => setReference(e.target.value)}
          required
        />
        <div className="flex flex-col-reverse gap-3 sm:flex-row">
          <Button type="button" variant="outline" size="lg" className="flex-1" icon={<ArrowRight className="size-4" />} onClick={onBack}>
            رجوع
          </Button>
          <Button type="submit" size="lg" className="flex-[1.4]" loading={submit.isPending} disabled={!valid}>
            إرسال للمراجعة
          </Button>
        </div>
      </form>
    </Card>
  );
}

function StatusCard({ topUp, onBack }: { topUp: InstaPayTopUp; onBack: () => void }) {
  const config = {
    UnderReview: {
      Icon: Clock,
      tone: 'text-gold-700 bg-gold-50 dark:bg-gold-600/10 dark:text-gold-600',
      title: 'جاري مراجعة التحويل',
      text: 'استلمنا الرقم المرجعي. هنتأكد من وصول التحويل وبعدها بيتضاف المبلغ لرصيدك وهيوصلك إشعار. مش لازم تفضل في الصفحة دي.',
    },
    Completed: {
      Icon: CheckCircle2,
      tone: 'text-success-600 bg-success-100 dark:bg-success-600/20',
      title: 'تم شحن المحفظة بنجاح',
      text: 'اتأكدنا من التحويل واتضاف المبلغ لرصيدك.',
    },
    Failed: {
      Icon: XCircle,
      tone: 'text-danger-600 bg-danger-100 dark:bg-danger-600/20',
      title: 'لم يتم تأكيد التحويل',
      text: topUp.rejectionReason ?? 'انتهت مهلة الطلب أو لم نتمكن من تأكيد التحويل.',
    },
  } as const;

  // 'Pending' is handled by the steps; anything unexpected falls back to the review wording.
  const { Icon, tone, title, text } = config[topUp.status as keyof typeof config] ?? config.UnderReview;

  return (
    <Card className="space-y-4 p-6 text-center">
      <span className={cx('mx-auto flex size-14 items-center justify-center rounded-full', tone)}>
        <Icon className="size-7" />
      </span>
      <div className="space-y-1.5">
        <h2 className="font-display text-lg font-bold text-nile-950 dark:text-sand-50">{title}</h2>
        <p className="text-sm text-nile-700/80 dark:text-sand-200/80">{text}</p>
      </div>
      <dl className="mx-auto grid max-w-xs grid-cols-2 gap-2 rounded-xl border border-nile-100 p-3 text-sm dark:border-nile-800">
        <dt className="text-nile-700/60 dark:text-sand-200/60">المبلغ</dt>
        <dd className="font-semibold text-nile-950 dark:text-sand-50">{formatMoney(topUp.amount)} جنيه</dd>
        {topUp.referenceNumber && (
          <>
            <dt className="text-nile-700/60 dark:text-sand-200/60">الرقم المرجعي</dt>
            <dd dir="ltr" className="break-all text-right font-semibold text-nile-950 dark:text-sand-50">{topUp.referenceNumber}</dd>
          </>
        )}
      </dl>
      <Button variant="outline" onClick={onBack}>
        الرجوع للمحفظة
      </Button>
    </Card>
  );
}
