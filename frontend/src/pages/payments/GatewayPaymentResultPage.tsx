import { useEffect, useRef } from 'react';
import { useSearchParams, Link } from 'react-router-dom';
import { CheckCircle2, Clock, XCircle } from 'lucide-react';
import { Card } from '../../components/ui/Card';
import { Spinner, ErrorState } from '../../components/ui/Feedback';
import { useGatewayTransactionStatus } from '../../hooks/usePayments';
import { api } from '../../lib/api';
import { formatCurrency } from '../../lib/utils';

/**
 * This is where Paymob:RedirectionUrl (see SECRETS.md) sends the
 * customer's browser back to after the hosted checkout. Only
 * merchant_order_id is trusted from the query string for *display*
 * purposes - everything else Paymob might also put in that URL (success,
 * pending, etc.) is ignored for that, since a redirect query string is
 * just as visible/editable to the person as any other URL. The status
 * actually shown here always comes from useGatewayTransactionStatus,
 * which asks the backend for what was actually recorded server-side.
 *
 * The one exception: on mount, this also POSTs the *entire* redirect
 * query string (including Paymob's own hmac) to
 * /payments/gateway/paymob/confirm-redirect - see WalletPage's identical
 * effect and PaymentsController.ConfirmPaymobRedirect's doc comment for
 * the full reasoning. In short: the installment normally only updates
 * via a separate, asynchronous webhook delivery from Paymob that can
 * fail to ever reach this server even when this redirect still shows up
 * - so this closes that gap by verifying and completing the same
 * transaction directly from this redirect's own HMAC-signed query
 * string, exactly as trustworthy as the webhook since forging a valid
 * signature needs the same shared secret this server already verifies
 * webhooks with. The polling below (via useGatewayTransactionStatus)
 * then picks up the result within a couple of seconds either way.
 */
export default function GatewayPaymentResultPage() {
  const [searchParams] = useSearchParams();
  // Paymob's unified-checkout redirect has used a few different casings/
  // nestings for this across API versions - check the couple of likely
  // spellings rather than assuming one exact contract we can't test here.
  const merchantOrderId =
    searchParams.get('merchant_order_id') ??
    searchParams.get('merchantOrderId') ??
    searchParams.get('order') ??
    searchParams.get('special_reference');

  const confirmedRedirectRef = useRef(false);
  useEffect(() => {
    if (confirmedRedirectRef.current) return;
    if (!searchParams.has('hmac') || !searchParams.has('merchant_order_id')) return;

    confirmedRedirectRef.current = true;
    api
      .post(`/payments/gateway/paymob/confirm-redirect?${searchParams.toString()}`)
      .catch(() => {
        // No action needed - if this genuinely fails (e.g. a tampered
        // link), the polling below simply keeps waiting on the real
        // webhook, same as before this effect existed.
      });
  }, [searchParams]);

  const { data, isLoading, isError } = useGatewayTransactionStatus(merchantOrderId);

  return (
    <div className="flex min-h-screen items-center justify-center bg-sand-50 dark:bg-nile-950 p-4">
      <Card className="w-full max-w-md p-8 text-center">
        {!merchantOrderId ? (
          <ErrorState message="تعذّر التعرّف على عملية الدفع - الرابط غير مكتمل." />
        ) : isError ? (
          <ErrorState message="تعذّر التحقق من حالة الدفع الآن. راجع سجل المدفوعات في الجمعية بعد قليل." />
        ) : isLoading || !data ? (
          <>
            <Spinner label="جاري التحقق من حالة الدفع..." />
            <p className="mt-2 text-xs text-nile-700/50 dark:text-sand-200/50">قد يستغرق هذا بضع ثوانٍ بعد إتمام الدفع.</p>
          </>
        ) : data.status === 'Completed' ? (
          <>
            <CheckCircle2 className="mx-auto size-14 text-success-600" />
            <h1 className="mt-4 font-display text-xl font-bold text-nile-950 dark:text-sand-50">تم الدفع بنجاح</h1>
            <p className="mt-1 text-sm text-nile-700/70 dark:text-sand-200/70">
              تم تحصيل {formatCurrency(data.amount)} وتحديث القسط تلقائيًا.
            </p>
          </>
        ) : data.status === 'Failed' ? (
          <>
            <XCircle className="mx-auto size-14 text-danger-600" />
            <h1 className="mt-4 font-display text-xl font-bold text-nile-950 dark:text-sand-50">لم تكتمل عملية الدفع</h1>
            <p className="mt-1 text-sm text-nile-700/70 dark:text-sand-200/70">
              {data.failureReason ?? 'فشلت عملية الدفع أو تم إلغاؤها. لم يُخصم أي مبلغ، ويمكنك المحاولة مرة أخرى.'}
            </p>
          </>
        ) : (
          <>
            <Clock className="mx-auto size-14 animate-pulse text-warning-600" />
            <h1 className="mt-4 font-display text-xl font-bold text-nile-950 dark:text-sand-50">الدفعة قيد المعالجة</h1>
            <p className="mt-1 text-sm text-nile-700/70 dark:text-sand-200/70">
              جاري تأكيد الدفعة مع بوابة الدفع - هيتحدّث القسط تلقائيًا بمجرد التأكيد.
            </p>
          </>
        )}

        <Link
          to="/dashboard"
          className="mt-6 inline-block rounded-lg bg-nile-900 px-5 py-2.5 text-sm font-semibold text-white hover:bg-nile-800"
        >
          العودة للرئيسية
        </Link>
      </Card>
    </div>
  );
}
