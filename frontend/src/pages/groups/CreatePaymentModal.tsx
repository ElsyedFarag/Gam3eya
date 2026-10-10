import { useEffect, useMemo, useState } from 'react';
import { Modal } from '../../components/ui/Modal';
import { Button } from '../../components/ui/Button';
import { Input, Select, Textarea } from '../../components/ui/Input';
import { Badge } from '../../components/ui/Card';
import { Spinner } from '../../components/ui/Feedback';
import { useGroupMembers } from '../../hooks/useMembers';
import { useMemberInstallments } from '../../hooks/useInstallments';
import { formatCurrency, formatDate, fullName, installmentStatusLabels, installmentStatusTone, paymentMethodLabels, roundToCents } from '../../lib/utils';
import type { CreatePaymentPayload, Currency, PaymentMethod } from '../../lib/types';

export function CreatePaymentModal({
  open,
  onClose,
  groupId,
  currency,
  onSubmit,
  loading,
}: {
  open: boolean;
  onClose: () => void;
  groupId: string;
  currency: Currency;
  onSubmit: (payload: CreatePaymentPayload) => void;
  loading?: boolean;
}) {
  const [memberId, setMemberId] = useState('');
  const [paymentDate, setPaymentDate] = useState(new Date().toISOString().slice(0, 10));
  const [paymentMethod, setPaymentMethod] = useState<PaymentMethod>('Cash');
  const [referenceNumber, setReferenceNumber] = useState('');
  const [notes, setNotes] = useState('');
  const [allocations, setAllocations] = useState<Record<string, string>>({});

  const { data: members } = useGroupMembers(groupId, { pageNumber: 1, pageSize: 100, status: 'Active' });
  const { data: installments, isLoading: loadingInstallments } = useMemberInstallments(memberId, {
    pageNumber: 1,
    pageSize: 50,
  });

  const unpaidInstallments = useMemo(
    () => (installments?.items ?? []).filter((i) => i.remainingAmount > 0 && i.status !== 'Cancelled'),
    [installments],
  );

  useEffect(() => {
    if (open) {
      setMemberId('');
      setPaymentDate(new Date().toISOString().slice(0, 10));
      setPaymentMethod('Cash');
      setReferenceNumber('');
      setNotes('');
      setAllocations({});
    }
  }, [open]);

  // The payment amount is derived from the chosen allocations rather than
  // typed independently - the backend requires the two to match exactly
  // (CreatePaymentCommandValidator), so having them as two separate fields
  // the user has to keep in sync by hand was a real source of "balanced
  // according to the UI's 0.01 tolerance, rejected by the server's exact
  // check" failures. Each allocation is rounded to cents first and then
  // summed (rather than summing raw floats and rounding once at the end),
  // so this total always matches exactly what handleSubmit sends as each
  // allocation's amount - no partial-cent drift between what's displayed
  // here and what's on the wire.
  const roundedAllocationAmounts = Object.values(allocations).map((v) => roundToCents(Number(v) || 0));
  const totalAllocated = roundToCents(roundedAllocationAmounts.reduce((sum, v) => sum + v, 0));
  const amountNumber = totalAllocated;
  const isBalanced = amountNumber > 0;

  function toggleInstallment(installmentId: string, remainingAmount: number) {
    setAllocations((prev) => {
      const next = { ...prev };
      if (next[installmentId] !== undefined) {
        delete next[installmentId];
      } else {
        next[installmentId] = String(remainingAmount);
      }
      return next;
    });
  }

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    const allocationItems = Object.entries(allocations)
      .filter(([, v]) => Number(v) > 0)
      .map(([installmentId, v]) => ({ installmentId, amount: roundToCents(Number(v)) }));

    onSubmit({
      groupId,
      groupMemberId: memberId,
      amount: amountNumber,
      paymentDate,
      paymentMethod,
      referenceNumber: referenceNumber || null,
      notes: notes || null,
      allocations: allocationItems,
    });
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      title="تسجيل دفعة جديدة"
      subtitle="اختار العضو والأقساط اللي هيتغطوا بالدفعة"
      size="lg"
      footer={
        <>
          <Button variant="outline" onClick={onClose} disabled={loading}>
            إلغاء
          </Button>
          <Button onClick={handleSubmit} loading={loading} disabled={!memberId || !isBalanced}>
            تسجيل الدفعة
          </Button>
        </>
      }
    >
      <form onSubmit={handleSubmit} className="space-y-4">
        <Select
          label="العضو"
          required
          placeholder="اختار العضو"
          value={memberId}
          onChange={(e) => {
            setMemberId(e.target.value);
            setAllocations({});
          }}
        >
          {members?.items.map((m) => (
            <option key={m.id} value={m.id}>
              {fullName(m.firstName, m.lastName)}
            </option>
          ))}
        </Select>

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <div>
            <label className="mb-1.5 block text-sm font-medium text-nile-900 dark:text-sand-100">قيمة الدفعة</label>
            <div className="flex h-10 items-center rounded-xl border border-nile-100 dark:border-nile-800 bg-sand-50 dark:bg-nile-950 px-3 text-sm font-semibold text-nile-950 dark:text-sand-50">
              {formatCurrency(amountNumber, currency)}
            </div>
            <p className="mt-1 text-xs text-nile-700/50 dark:text-sand-200/50">تُحسب تلقائيًا من مجموع الأقساط المختارة أسفل</p>
          </div>
          <Select label="طريقة الدفع" required value={paymentMethod} onChange={(e) => setPaymentMethod(e.target.value as PaymentMethod)}>
            {Object.entries(paymentMethodLabels).map(([k, v]) => (
              <option key={k} value={k}>
                {v}
              </option>
            ))}
          </Select>
        </div>

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <Input
            label="تاريخ الدفع"
            type="date"
            value={paymentDate}
            onChange={(e) => setPaymentDate(e.target.value)}
          />
          <Input
            label="رقم مرجعي (اختياري)"
            value={referenceNumber}
            onChange={(e) => setReferenceNumber(e.target.value)}
          />
        </div>

        <Textarea label="ملاحظات (اختياري)" value={notes} onChange={(e) => setNotes(e.target.value)} />

        {memberId && (
          <div>
            <div className="mb-2 flex items-center justify-between">
              <span className="text-sm font-medium text-nile-900 dark:text-sand-100">توزيع الدفعة على الأقساط</span>
              <span className={`text-xs font-semibold ${isBalanced ? 'text-success-600' : 'text-warning-600'}`}>
                {isBalanced ? `الإجمالي: ${formatCurrency(totalAllocated, currency)}` : 'اختار قسط واحد على الأقل'}
              </span>
            </div>
            {loadingInstallments ? (
              <Spinner label="جاري تحميل الأقساط..." />
            ) : unpaidInstallments.length === 0 ? (
              <p className="rounded-xl border border-nile-100 dark:border-nile-800 p-4 text-center text-sm text-nile-700/50 dark:text-sand-200/50">
                العضو ده مفيهوش أقساط مستحقة
              </p>
            ) : (
              <div className="max-h-56 space-y-2 overflow-y-auto rounded-xl border border-nile-100 dark:border-nile-800 p-2">
                {unpaidInstallments.map((inst) => {
                  const checked = allocations[inst.id] !== undefined;
                  return (
                    <label
                      key={inst.id}
                      className="flex items-center gap-3 rounded-lg px-2.5 py-2 hover:bg-sand-50 dark:hover:bg-nile-800/40"
                    >
                      <input
                        type="checkbox"
                        checked={checked}
                        onChange={() => toggleInstallment(inst.id, inst.remainingAmount)}
                        className="size-4 rounded border-nile-300 text-nile-700 dark:text-sand-200 focus:ring-nile-500"
                      />
                      <div className="flex-1">
                        <div className="flex items-center gap-2 text-sm font-medium text-nile-950 dark:text-sand-50">
                          دورة #{inst.cycleNumber}
                          <Badge tone={installmentStatusTone(inst.status)} dot={false}>
                            {installmentStatusLabels[inst.status]}
                          </Badge>
                        </div>
                        <p className="text-xs text-nile-700/50 dark:text-sand-200/50">
                          مستحق {formatDate(inst.dueDate)} · متبقي {formatCurrency(inst.remainingAmount, currency)}
                        </p>
                      </div>
                      {checked && (
                        <input
                          type="number"
                          min={0.01}
                          max={inst.remainingAmount}
                          step="0.01"
                          value={allocations[inst.id]}
                          onChange={(e) =>
                            setAllocations((prev) => ({ ...prev, [inst.id]: e.target.value }))
                          }
                          className="w-24 rounded-lg border border-nile-200 dark:border-nile-700 px-2 py-1 text-sm"
                        />
                      )}
                    </label>
                  );
                })}
              </div>
            )}
          </div>
        )}
      </form>
    </Modal>
  );
}
