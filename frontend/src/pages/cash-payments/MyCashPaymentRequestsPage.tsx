import { useState } from 'react';
import toast from 'react-hot-toast';
import { Banknote, X } from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { EmptyState, ErrorState, Spinner, ConfirmDialog } from '../../components/ui/Feedback';
import { useCancelCashPaymentRequest, useMyCashPaymentRequests } from '../../hooks/useCashPaymentRequests';
import { useIdempotencyKey } from '../../hooks/usePayments';
import { getErrorMessage } from '../../lib/api';
import { cashPaymentRequestStatusLabels, cashPaymentRequestStatusTone, formatCurrency, formatDate, fullName } from '../../lib/utils';
import type { CashPaymentRequestResponse } from '../../lib/types';

/**
 * Every cash payment request the current user has ever submitted -
 * whether for themselves or as an active guarantor for someone else - so
 * they can track whether a collector/manager has confirmed it yet
 * without having to ask around. See PayInstallmentModal for where these
 * get created.
 */
export default function MyCashPaymentRequestsPage() {
  const { data, isLoading, isError, error, refetch } = useMyCashPaymentRequests();
  const cancel = useCancelCashPaymentRequest();

  const [cancelTarget, setCancelTarget] = useState<CashPaymentRequestResponse | null>(null);
  const cancelIdempotencyKey = useIdempotencyKey(cancelTarget?.id ?? null);

  return (
    <div className="space-y-6">
      <div>
        <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">طلبات الدفع الكاش</h2>
        <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">
          طلبات الدفع الكاش اللي قدّمتها، وحالة كل طلب - القسط ما بيتحدثش إلا بعد تأكيد المحصّل أو المدير.
        </p>
      </div>

      {isLoading ? (
        <Spinner />
      ) : isError ? (
        <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
      ) : !data || data.length === 0 ? (
        <Card>
          <EmptyState
            icon={<Banknote className="size-6 text-nile-500" />}
            title="مفيش طلبات دفع كاش لسه"
            description="لما تطلب دفع قسط كاش من صفحة الأقساط، هيظهر هنا."
          />
        </Card>
      ) : (
        <div className="space-y-3">
          {data.map((r) => (
            <Card key={r.id} className="flex flex-wrap items-center justify-between gap-4 p-4">
              <div>
                <div className="flex items-center gap-2">
                  <p className="font-semibold text-nile-950 dark:text-sand-50">{formatCurrency(r.amount, r.groupCurrency)}</p>
                  <Badge tone={cashPaymentRequestStatusTone(r.status)}>
                    {cashPaymentRequestStatusLabels[r.status]}
                  </Badge>
                </div>
                <p className="mt-1 text-xs text-nile-700/50 dark:text-sand-200/50">
                  في جمعية "{r.groupName}"
                  {(r.memberFirstName || r.memberLastName) && (
                    <> · لصالح {fullName(r.memberFirstName, r.memberLastName)}</>
                  )}
                  {' · '}
                  {formatDate(r.createdAt)}
                </p>
                {r.status === 'Rejected' && r.rejectionReason && (
                  <p className="mt-1 text-xs text-danger-600">سبب الرفض: {r.rejectionReason}</p>
                )}
              </div>
              {r.status === 'PendingConfirmation' && (
                <Button
                  size="sm"
                  variant="outline"
                  icon={<X className="size-4" />}
                  onClick={() => setCancelTarget(r)}
                >
                  إلغاء الطلب
                </Button>
              )}
            </Card>
          ))}
        </div>
      )}

      <ConfirmDialog
        open={!!cancelTarget}
        onClose={() => setCancelTarget(null)}
        onConfirm={() =>
          cancelTarget &&
          cancel.mutate(
            { id: cancelTarget.id, idempotencyKey: cancelIdempotencyKey },
            {
              onSuccess: () => {
                toast.success('تم إلغاء الطلب');
                setCancelTarget(null);
              },
              onError: (err) => toast.error(getErrorMessage(err)),
            },
          )
        }
        title="إلغاء طلب الدفع"
        description={cancelTarget ? `متأكد إنك عايز تلغي طلب دفعك بقيمة ${formatCurrency(cancelTarget.amount, cancelTarget.groupCurrency)}؟` : ''}
        danger
        loading={cancel.isPending}
      />
    </div>
  );
}
