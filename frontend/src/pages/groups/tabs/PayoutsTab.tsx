import { useState } from 'react';
import toast from 'react-hot-toast';
import { Banknote, Wallet, XCircle } from 'lucide-react';
import { Badge } from '../../../components/ui/Card';
import { Button } from '../../../components/ui/Button';
import { Select } from '../../../components/ui/Input';
import { Table, type Column } from '../../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, Spinner, ConfirmDialog } from '../../../components/ui/Feedback';
import { useCancelPayout, useGroupPayouts, usePayPayout, useRequestVodafoneCashPayout } from '../../../hooks/usePayouts';
import { useAuthStore } from '../../../store/authStore';
import { getErrorMessage } from '../../../lib/api';
import { formatCurrency, formatDate, fullName, payoutStatusLabels, payoutStatusTone } from '../../../lib/utils';
import type { Currency, PayoutResponse, PayoutStatus } from '../../../lib/types';
import { PayPayoutModal } from '../PayPayoutModal';
import { RequestVodafoneCashPayoutModal } from '../RequestVodafoneCashPayoutModal';

export function PayoutsTab({
  groupId,
  currency,
  isManager,
}: {
  groupId: string;
  currency: Currency;
  /** Owner/Manager only (matches PaymentAuthorizationGuard's Payout roles) - gates the manual "صرف يدوي"/إلغاء actions. */
  isManager: boolean;
}) {
  const currentUserId = useAuthStore((s) => s.user?.userId);
  const [pageNumber, setPageNumber] = useState(1);
  const [status, setStatus] = useState<PayoutStatus | ''>('');
  const [payTarget, setPayTarget] = useState<PayoutResponse | null>(null);
  const [requestTarget, setRequestTarget] = useState<PayoutResponse | null>(null);
  const [cancelTarget, setCancelTarget] = useState<PayoutResponse | null>(null);
  const [cancelReason, setCancelReason] = useState('');

  const { data, isLoading, isError, error, refetch } = useGroupPayouts(groupId, {
    pageNumber,
    pageSize: 10,
    status: status || undefined,
  });

  const payPayout = usePayPayout(groupId);
  const requestPayout = useRequestVodafoneCashPayout(groupId);
  const cancelPayout = useCancelPayout(groupId);

  function handleCancel() {
    if (!cancelTarget) return;
    cancelPayout.mutate(
      { id: cancelTarget.id, reason: cancelReason },
      {
        onSuccess: () => {
          toast.success('تم إلغاء المستحق');
          setCancelTarget(null);
          setCancelReason('');
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  function handleRequestPayout() {
    if (!requestTarget) return;
    requestPayout.mutate(
      { id: requestTarget.id, payload: {} },
      {
        onSuccess: () => {
          toast.success('تم إضافة المبلغ لرصيد محفظتك بنجاح');
          setRequestTarget(null);
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  const columns: Column<PayoutResponse>[] = [
    { header: 'الدورة', cell: (p) => `#${p.cycleNumber}` },
    { header: 'المستفيد', cell: (p) => fullName(p.beneficiaryFirstName, p.beneficiaryLastName) },
    { header: 'القيمة', cell: (p) => formatCurrency(p.amount, currency) },
    { header: 'تاريخ الصرف', cell: (p) => formatDate(p.payoutDate) },
    { header: 'الحالة', cell: (p) => <Badge tone={payoutStatusTone(p.status)}>{payoutStatusLabels[p.status]}</Badge> },
    {
      header: '',
      cell: (p) => {
        const isMyPayout = !!currentUserId && p.beneficiaryUserId === currentUserId;
        const canRequest = isMyPayout && (p.status === 'Pending' || p.status === 'Failed');

        if (canRequest) {
          return (
            <div className="flex items-center justify-end gap-1.5">
              <Button
                size="sm"
                variant="gold"
                icon={<Banknote className="size-3.5" />}
                onClick={() => setRequestTarget(p)}
              >
                اطلب مستحقك
              </Button>
            </div>
          );
        }

        if (p.status !== 'Pending' && p.status !== 'Failed') {
          return null;
        }

        if (!isManager) {
          // Not this beneficiary and not a manager - nothing this caller
          // could do here would succeed server-side, so show nothing
          // rather than a doomed-to-403 button (the exact bug this
          // whole pass through the Payments/Payouts tabs was fixing).
          return null;
        }

        return (
          <div className="flex items-center justify-end gap-1.5">
            <Button size="sm" variant="gold" icon={<Wallet className="size-3.5" />} onClick={() => setPayTarget(p)}>
              صرف يدوي
            </Button>
            <button
              title="إلغاء"
              onClick={() => setCancelTarget(p)}
              className="rounded-lg p-1.5 text-danger-600/70 hover:bg-danger-100 hover:text-danger-600 dark:hover:bg-danger-600/20"
            >
              <XCircle className="size-4" />
            </button>
          </div>
        );
      },
    },
  ];

  return (
    <div className="space-y-4">
      <Select
        placeholder="كل الحالات"
        className="max-w-[180px]"
        value={status}
        onChange={(e) => {
          setStatus(e.target.value as PayoutStatus | '');
          setPageNumber(1);
        }}
      >
        {Object.entries(payoutStatusLabels).map(([k, v]) => (
          <option key={k} value={k}>
            {v}
          </option>
        ))}
      </Select>

      {isLoading ? (
        <Spinner />
      ) : isError ? (
        <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
      ) : !data || data.items.length === 0 ? (
        <EmptyState title="مفيش مستحقات لسه" description="المستحقات بتتولد تلقائيًا مع الدورات." />
      ) : (
        <div className="-mx-5 overflow-hidden border-y border-nile-100 dark:border-nile-800 sm:mx-0 sm:rounded-xl sm:border">
          <Table columns={columns} rows={data.items} keyExtractor={(p) => p.id} />
          <Pagination
            pageNumber={data.pageNumber}
            totalPages={data.totalPages}
            totalCount={data.totalCount}
            pageSize={data.pageSize}
            onPageChange={setPageNumber}
          />
        </div>
      )}

      <RequestVodafoneCashPayoutModal
        open={!!requestTarget}
        onClose={() => setRequestTarget(null)}
        loading={requestPayout.isPending}
        payout={requestTarget}
        currency={currency}
        onSubmit={handleRequestPayout}
      />

      <PayPayoutModal
        open={!!payTarget}
        onClose={() => setPayTarget(null)}
        loading={payPayout.isPending}
        payout={payTarget}
        currency={currency}
        onSubmit={(payload) => {
          if (!payTarget) return;
          payPayout.mutate(
            { id: payTarget.id, payload },
            {
              onSuccess: () => {
                toast.success('تم صرف المستحق بنجاح');
                setPayTarget(null);
              },
              onError: (err) => toast.error(getErrorMessage(err)),
            },
          );
        }}
      />

      <ConfirmDialog
        open={!!cancelTarget}
        onClose={() => {
          setCancelTarget(null);
          setCancelReason('');
        }}
        onConfirm={handleCancel}
        title="إلغاء المستحق"
        description="هيتم إلغاء صرف هذا المستحق للمستفيد."
        confirmLabel="إلغاء المستحق"
        danger
        reasonRequired
        reason={cancelReason}
        onReasonChange={setCancelReason}
        loading={cancelPayout.isPending}
      />
    </div>
  );
}
