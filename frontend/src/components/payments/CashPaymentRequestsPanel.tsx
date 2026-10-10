import { useState } from 'react';
import toast from 'react-hot-toast';
import { Banknote, Check, X } from 'lucide-react';
import { Badge } from '../ui/Card';
import { Button } from '../ui/Button';
import { Spinner, ConfirmDialog } from '../ui/Feedback';
import {
  useConfirmCashPaymentRequest,
  useGroupCashPaymentRequests,
  useRejectCashPaymentRequest,
} from '../../hooks/useCashPaymentRequests';
import { useIdempotencyKey } from '../../hooks/usePayments';
import { getErrorMessage } from '../../lib/api';
import { formatCurrency, formatDate, fullName } from '../../lib/utils';
import type { CashPaymentRequestResponse, Currency } from '../../lib/types';

/**
 * The collector/manager queue: cash claims members submitted themselves
 * (see PayInstallmentModal's "دفع كاش" option) that are waiting for
 * someone to confirm the money actually arrived. Confirming/rejecting is
 * enforced server-side (Owner/Manager/Collector, never the requester
 * themselves) - this panel renders the same for everyone who can view the
 * group, and simply surfaces the server's 403 as a toast if someone
 * without the role tries to act, rather than hiding the buttons (matches
 * how CreatePaymentModal/PaymentsTab handle authorization elsewhere in
 * this app).
 */
export function CashPaymentRequestsPanel({ groupId, currency }: { groupId: string; currency: Currency }) {
  const [rejectTarget, setRejectTarget] = useState<CashPaymentRequestResponse | null>(null);
  const [rejectReason, setRejectReason] = useState('');

  const { data, isLoading } = useGroupCashPaymentRequests(groupId, { pageSize: 20 });
  const confirm = useConfirmCashPaymentRequest();
  const reject = useRejectCashPaymentRequest();

  const confirmIdempotencyKey = useIdempotencyKey(null);
  const rejectIdempotencyKey = useIdempotencyKey(rejectTarget?.id ?? null);

  const requests = data?.items ?? [];

  if (isLoading) {
    return <Spinner />;
  }

  if (requests.length === 0) {
    return null;
  }

  function handleConfirm(request: CashPaymentRequestResponse) {
    confirm.mutate(
      { id: request.id, idempotencyKey: `${confirmIdempotencyKey}-${request.id}` },
      {
        onSuccess: () => toast.success('تم تأكيد الدفعة وتسجيلها'),
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  function handleReject() {
    if (!rejectTarget) return;
    reject.mutate(
      { id: rejectTarget.id, reason: rejectReason, idempotencyKey: rejectIdempotencyKey },
      {
        onSuccess: () => {
          toast.success('تم رفض الطلب');
          setRejectTarget(null);
          setRejectReason('');
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <div className="mb-4 overflow-hidden rounded-xl border border-gold-200 bg-gold-50/40 dark:border-gold-600/30 dark:bg-gold-600/10">
      <div className="flex items-center gap-2 border-b border-gold-200 bg-gold-100/50 px-4 py-2.5 dark:border-gold-600/30 dark:bg-gold-600/10">
        <Banknote className="size-4 text-gold-700" />
        <h3 className="text-sm font-semibold text-nile-950 dark:text-sand-50">
          طلبات دفع كاش بانتظار التأكيد
        </h3>
        <Badge tone="warning" dot={false}>
          {requests.length}
        </Badge>
      </div>

      <ul className="divide-y divide-gold-100 dark:divide-gold-600/20">
        {requests.map((r) => (
            <li key={r.id} className="flex flex-wrap items-center justify-between gap-3 px-4 py-3">
              <div className="min-w-0">
                <p className="text-sm font-medium text-nile-950 dark:text-sand-50">
                  {fullName(r.memberFirstName, r.memberLastName)}
                  {r.requestedByName && (
                    <span className="text-nile-700/50 dark:text-sand-200/50"> — طلبها {r.requestedByName}</span>
                  )}
                </p>
                <p className="text-xs text-nile-700/60 dark:text-sand-200/60">
                  {formatCurrency(r.amount, currency)} · {formatDate(r.createdAt)}
                  {r.notes ? ` · ${r.notes}` : ''}
                </p>
              </div>
              <div className="flex items-center gap-1.5">
                <Button
                  size="sm"
                  variant="outline"
                  icon={<X className="size-3.5" />}
                  onClick={() => setRejectTarget(r)}
                >
                  رفض
                </Button>
                <Button
                  size="sm"
                  icon={<Check className="size-3.5" />}
                  loading={confirm.isPending && confirm.variables?.id === r.id}
                  onClick={() => handleConfirm(r)}
                >
                  تأكيد الاستلام
                </Button>
              </div>
            </li>
        ))}
      </ul>

      <ConfirmDialog
        open={!!rejectTarget}
        onClose={() => {
          setRejectTarget(null);
          setRejectReason('');
        }}
        onConfirm={handleReject}
        title="رفض طلب الدفع الكاش"
        description="هيتم إبلاغ العضو برفض طلبه والسبب. القسط لن يتأثر لأنه أصلًا لم يتغير."
        confirmLabel="رفض الطلب"
        danger
        reasonRequired
        reason={rejectReason}
        onReasonChange={setRejectReason}
        loading={reject.isPending}
      />
    </div>
  );
}
