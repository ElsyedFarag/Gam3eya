import { useEffect, useRef, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { useQueryClient } from '@tanstack/react-query';
import toast from 'react-hot-toast';
import { Copy } from 'lucide-react';
import { Badge, Card } from '../components/ui/Card';
import { Button } from '../components/ui/Button';
import { ErrorState, Spinner } from '../components/ui/Feedback';
import { PaymentLogo } from '../components/wallet/PaymentLogo';
import { TopUpResultCard } from '../components/wallet/TopUpResultCard';
import { useCreateFawryReference, useNativeTopUp } from '../hooks/useWallet';
import { getErrorMessage } from '../lib/api';
import { formatDate } from '../lib/utils';
import { formatMoney } from '../components/wallet/walletFormat';

/**
 * Pay through Fawry: "إنشاء كود مرجعي" asks the server for a Fawry reference code, which the member
 * pays at any Fawry outlet or in the Fawry app - possibly days later. The wallet is credited by Paymob's
 * HMAC-verified webhook once it reports the payment; this page only shows the state the API reports
 * (it re-checks by itself) and never changes a balance.
 */
export default function FawryTopUpPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { data, isLoading, isError, error, refetch } = useNativeTopUp(id);
  const createReference = useCreateFawryReference();
  const [createdReference, setCreatedReference] = useState<string | null>(null);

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

  if (isError || !data || data.method !== 'Fawry') {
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

  const reference = data.fawryReference ?? createdReference;

  async function copyReference() {
    if (!reference) return;
    try {
      await navigator.clipboard.writeText(reference);
      toast.success('تم نسخ الكود');
    } catch {
      toast.error('تعذر النسخ، انسخه يدويًا');
    }
  }

  function handleCreate() {
    createReference.mutate(data!.transactionId, {
      onSuccess: (result) => setCreatedReference(result.reference),
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  }

  return (
    <div className="mx-auto max-w-md space-y-4">
      {/* Invoice summary */}
      <Card className="space-y-3 p-5">
        <p dir="ltr" className="text-right font-display text-3xl font-extrabold text-nile-950 dark:text-sand-50">
          {formatMoney(data.amount)} {data.currency}
        </p>
        <div className="flex flex-wrap items-center gap-2 text-sm text-nile-700/70 dark:text-sand-200/70">
          <Badge tone="warning">غير مدفوعة</Badge>
          <span>• تاريخ الإنشاء {formatDate(data.createdAt)}</span>
        </div>
        <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 border-t border-nile-100 pt-3 text-sm dark:border-nile-800">
          <dt className="text-nile-700/60 dark:text-sand-200/60">من</dt>
          <dd className="font-medium text-nile-950 dark:text-sand-50">Gam3eya</dd>
          <dt className="text-nile-700/60 dark:text-sand-200/60">رقم الطلب</dt>
          <dd dir="ltr" className="text-right font-mono text-xs text-nile-950 dark:text-sand-50">#{data.transactionId.slice(0, 8).toUpperCase()}</dd>
        </dl>
      </Card>

      {/* Items */}
      <Card className="space-y-2 p-5">
        <p className="text-sm font-semibold text-nile-950 dark:text-sand-50">العناصر (1)</p>
        <div className="flex items-center justify-between text-sm">
          <span>شحن رصيد المحفظة (x1)</span>
          <span dir="ltr">
            {data.currency} {formatMoney(data.amount)}
          </span>
        </div>
      </Card>

      {/* Payment method + reference code */}
      <Card className="space-y-4 p-5">
        <div>
          <h2 className="font-display text-lg font-bold text-nile-950 dark:text-sand-50">طريقة الدفع</h2>
          <p className="text-sm text-nile-700/70 dark:text-sand-200/70">ادفع لدى أي وكيل فوري أو عبر تطبيق فوري</p>
        </div>

        <div className="flex items-center justify-between rounded-xl border border-nile-100 bg-nile-50/40 px-4 py-3 dark:border-nile-800 dark:bg-nile-800/40">
          <span className="font-medium">فوري</span>
          <PaymentLogo id="fawry" label="فوري" />
        </div>

        {reference ? (
          <div className="space-y-3">
            <div className="rounded-2xl border-2 border-dashed border-nile-300 p-4 text-center dark:border-nile-600">
              <p className="text-xs text-nile-700/70 dark:text-sand-200/70">الكود المرجعي</p>
              <p dir="ltr" className="mt-1 break-all font-mono text-3xl font-extrabold tracking-widest text-nile-950 dark:text-sand-50">
                {reference}
              </p>
              <Button variant="outline" size="sm" className="mt-3" icon={<Copy className="size-3.5" />} onClick={copyReference}>
                نسخ الكود
              </Button>
            </div>
            <ol className="list-decimal space-y-1 pr-5 text-sm leading-7 text-nile-900 dark:text-sand-100">
              <li>روح لأي فرع أو ماكينة فوري، أو افتح تطبيق فوري.</li>
              <li>اطلب الدفع بالكود المرجعي وادفع {formatMoney(data.amount)} جنيه.</li>
              <li>الرصيد بيتضاف تلقائيًا بعد الدفع (ممكن ياخد وقت). ولو نسيت الكود هتلاقيه في الإشعارات.</li>
            </ol>
            <p className="flex items-center justify-center gap-2 text-xs text-nile-700/60 dark:text-sand-200/60">
              <span className="size-3 animate-spin rounded-full border-2 border-current border-t-transparent" />
              الصفحة بتتحدث لوحدها أول ما الدفع يتأكد.
            </p>
          </div>
        ) : (
          <Button size="lg" className="w-full" loading={createReference.isPending} onClick={handleCreate}>
            إنشاء كود مرجعي
          </Button>
        )}

        <Button variant="ghost" className="w-full" onClick={backToWallet}>
          الرجوع للمحفظة
        </Button>
      </Card>
    </div>
  );
}
