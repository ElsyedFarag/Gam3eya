import { useState } from 'react';
import toast from 'react-hot-toast';
import { Download, Plus, RotateCcw } from 'lucide-react';
import { Badge } from '../../../components/ui/Card';
import { Button } from '../../../components/ui/Button';
import { Select } from '../../../components/ui/Input';
import { Table, type Column } from '../../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, Spinner, ConfirmDialog } from '../../../components/ui/Feedback';
import { downloadReceipt, useCreatePayment, useGroupPayments, useIdempotencyKey, useReversePayment } from '../../../hooks/usePayments';
import { getErrorMessage } from '../../../lib/api';
import { formatCurrency, formatDate, fullName, paymentMethodLabels } from '../../../lib/utils';
import type { Currency, PaymentMethod, PaymentResponse } from '../../../lib/types';
import { CreatePaymentModal } from '../CreatePaymentModal';
import { CashPaymentRequestsPanel } from '../../../components/payments/CashPaymentRequestsPanel';

export function PaymentsTab({
  groupId,
  currency,
  canRecordPayments,
  canReversePayments,
}: {
  groupId: string;
  currency: Currency;
  /** Owner/Manager/Collector (matches PaymentAuthorizationGuard.RecordRoles) - gates "تسجيل دفعة". */
  canRecordPayments: boolean;
  /** Owner/Manager only (matches PaymentAuthorizationGuard.ReverseRoles - Collector can record but not reverse) - gates the per-row reverse action. */
  canReversePayments: boolean;
}) {
  const [pageNumber, setPageNumber] = useState(1);
  const [method, setMethod] = useState<PaymentMethod | ''>('');
  const [createOpen, setCreateOpen] = useState(false);
  const [reverseTarget, setReverseTarget] = useState<PaymentResponse | null>(null);
  const [reverseReason, setReverseReason] = useState('');

  const { data, isLoading, isError, error, refetch } = useGroupPayments(groupId, {
    pageNumber,
    pageSize: 10,
    paymentMethod: method || undefined,
  });

  const createPayment = useCreatePayment(groupId);
  const reversePayment = useReversePayment(groupId);
  // createOpen going from false->true, or reverseTarget pointing at a
  // different payment, are the only two moments that count as "a new
  // distinct action started" for these two mutations - unlike
  // PayInstallmentModal, this component (and its child CreatePaymentModal)
  // stay mounted for the tab's whole lifetime across many separate
  // submissions, so a plain useRef-at-mount key would wrongly get reused
  // forever. See useIdempotencyKey's doc comment.
  const createIdempotencyKey = useIdempotencyKey(createOpen);
  const reverseIdempotencyKey = useIdempotencyKey(reverseTarget?.id ?? null);

  async function handleDownload(p: PaymentResponse) {
    try {
      await downloadReceipt(p.id, `receipt-${p.id.slice(0, 8)}.pdf`);
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  }

  function handleReverse() {
    if (!reverseTarget) return;
    reversePayment.mutate(
      { id: reverseTarget.id, reason: reverseReason, idempotencyKey: reverseIdempotencyKey },
      {
        onSuccess: () => {
          toast.success('تم عكس الدفعة بنجاح');
          setReverseTarget(null);
          setReverseReason('');
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  const columns: Column<PaymentResponse>[] = [
    { header: 'العضو', cell: (p) => fullName(p.memberFirstName, p.memberLastName) },
    { header: 'القيمة', cell: (p) => formatCurrency(p.amount, currency) },
    { header: 'طريقة الدفع', cell: (p) => paymentMethodLabels[p.paymentMethod] },
    { header: 'التاريخ', cell: (p) => formatDate(p.paymentDate) },
    {
      header: 'الأقساط',
      cell: (p) => (
        <span className="text-xs text-nile-700/60 dark:text-sand-200/60">
          {p.allocations.length} قسط{p.allocations.length !== 1 ? '' : ''}
        </span>
      ),
    },
    {
      header: 'الحالة',
      cell: (p) => (p.isReversed ? <Badge tone="danger">معكوسة</Badge> : <Badge tone="success">سارية</Badge>),
    },
    {
      header: '',
      cell: (p) => (
        <div className="flex items-center justify-end gap-1.5">
          <button
            title="تحميل الإيصال"
            onClick={() => handleDownload(p)}
            className="rounded-lg p-1.5 text-nile-700/60 dark:text-sand-200/60 hover:bg-sand-100 hover:text-nile-900 dark:hover:bg-nile-800 dark:hover:text-sand-50"
          >
            <Download className="size-4" />
          </button>
          {!p.isReversed && canReversePayments && (
            <button
              title="عكس الدفعة"
              onClick={() => setReverseTarget(p)}
              className="rounded-lg p-1.5 text-danger-600/70 hover:bg-danger-100 hover:text-danger-600 dark:hover:bg-danger-600/20"
            >
              <RotateCcw className="size-4" />
            </button>
          )}
        </div>
      ),
    },
  ];

  return (
    <div className="space-y-4">
      <CashPaymentRequestsPanel groupId={groupId} currency={currency} />

      <div className="flex flex-wrap items-center justify-between gap-3">
        <Select
          placeholder="كل طرق الدفع"
          className="max-w-[180px]"
          value={method}
          onChange={(e) => {
            setMethod(e.target.value as PaymentMethod | '');
            setPageNumber(1);
          }}
        >
          {Object.entries(paymentMethodLabels).map(([k, v]) => (
            <option key={k} value={k}>
              {v}
            </option>
          ))}
        </Select>
        {canRecordPayments && (
          <Button size="sm" icon={<Plus className="size-4" />} onClick={() => setCreateOpen(true)}>
            تسجيل دفعة
          </Button>
        )}
      </div>

      {isLoading ? (
        <Spinner />
      ) : isError ? (
        <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
      ) : !data || data.items.length === 0 ? (
        <EmptyState
          title="مفيش دفعات مسجلة"
          description="سجّل أول دفعة لعضو وهتتوزع تلقائيًا على أقساطه المستحقة."
          action={
            canRecordPayments ? (
              <Button size="sm" icon={<Plus className="size-4" />} onClick={() => setCreateOpen(true)}>
                تسجيل دفعة
              </Button>
            ) : undefined
          }
        />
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

      <CreatePaymentModal
        open={createOpen}
        onClose={() => setCreateOpen(false)}
        groupId={groupId}
        currency={currency}
        loading={createPayment.isPending}
        onSubmit={(payload) =>
          createPayment.mutate(
            { payload, idempotencyKey: createIdempotencyKey },
            {
              onSuccess: () => {
                toast.success('تم تسجيل الدفعة بنجاح');
                setCreateOpen(false);
              },
              onError: (err) => toast.error(getErrorMessage(err)),
            },
          )
        }
      />

      <ConfirmDialog
        open={!!reverseTarget}
        onClose={() => {
          setReverseTarget(null);
          setReverseReason('');
        }}
        onConfirm={handleReverse}
        title="عكس الدفعة"
        description="هيتم التراجع عن أثر الدفعة دي على كل الأقساط المرتبطة بيها. الإجراء ده بيتسجل في سجل التدقيق."
        confirmLabel="عكس الدفعة"
        danger
        reasonRequired
        reason={reverseReason}
        onReasonChange={setReverseReason}
        loading={reversePayment.isPending}
      />
    </div>
  );
}
