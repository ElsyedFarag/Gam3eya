import { useEffect, useState } from 'react';
import { Modal } from '../../components/ui/Modal';
import { Button } from '../../components/ui/Button';
import { Input, Select, Textarea } from '../../components/ui/Input';
import { currencyLabels, frequencyLabels, toInputDate } from '../../lib/utils';
import type { Currency, Frequency, GroupRequestPayload, GroupResponse } from '../../lib/types';

const emptyForm: GroupRequestPayload = {
  name: '',
  description: '',
  contributionAmount: 0,
  frequency: 'Monthly',
  startDate: new Date().toISOString().slice(0, 10),
  endDate: null,
  currency: 'EGP',
};

export function GroupFormModal({
  open,
  onClose,
  onSubmit,
  loading,
  initial,
}: {
  open: boolean;
  onClose: () => void;
  onSubmit: (payload: GroupRequestPayload) => void;
  loading?: boolean;
  initial?: GroupResponse;
}) {
  const [form, setForm] = useState<GroupRequestPayload>(emptyForm);

  useEffect(() => {
    if (open) {
      setForm(
        initial
          ? {
              name: initial.name,
              description: initial.description ?? '',
              contributionAmount: initial.contributionAmount,
              frequency: initial.frequency,
              startDate: toInputDate(initial.startDate),
              endDate: initial.endDate ? toInputDate(initial.endDate) : null,
              currency: initial.currency,
            }
          : emptyForm,
      );
    }
  }, [open, initial]);

  function update<K extends keyof GroupRequestPayload>(key: K, value: GroupRequestPayload[K]) {
    setForm((f) => ({ ...f, [key]: value }));
  }

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    onSubmit({
      ...form,
      endDate: form.endDate || null,
      description: form.description || null,
    });
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      title={initial ? 'تعديل بيانات الجمعية' : 'إنشاء جمعية جديدة'}
      subtitle={initial ? undefined : 'هتبقى العضو المالك (Owner) تلقائيًا بعد الإنشاء'}
      footer={
        <>
          <Button variant="outline" onClick={onClose} disabled={loading}>
            إلغاء
          </Button>
          <Button onClick={handleSubmit} loading={loading}>
            {initial ? 'حفظ التعديلات' : 'إنشاء الجمعية'}
          </Button>
        </>
      }
    >
      <form onSubmit={handleSubmit} className="space-y-4" id="group-form">
        <Input
          label="اسم الجمعية"
          required
          value={form.name}
          onChange={(e) => update('name', e.target.value)}
          placeholder="مثال: جمعية الموظفين 2026"
        />
        <Textarea
          label="الوصف (اختياري)"
          value={form.description ?? ''}
          onChange={(e) => update('description', e.target.value)}
          placeholder="وصف مختصر عن الجمعية والهدف منها"
        />
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <Input
            label="قيمة القسط"
            type="number"
            min={1}
            step="0.01"
            required
            value={form.contributionAmount || ''}
            onChange={(e) => update('contributionAmount', Number(e.target.value))}
          />
          <Select
            label="العملة"
            required
            value={form.currency}
            onChange={(e) => update('currency', e.target.value as Currency)}
          >
            {Object.entries(currencyLabels).map(([k, v]) => (
              <option key={k} value={k}>
                {v}
              </option>
            ))}
          </Select>
        </div>
        <Select
          label="تكرار التحصيل"
          required
          value={form.frequency}
          onChange={(e) => update('frequency', e.target.value as Frequency)}
        >
          {Object.entries(frequencyLabels).map(([k, v]) => (
            <option key={k} value={k}>
              {v}
            </option>
          ))}
        </Select>
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <Input
            label="تاريخ البدء"
            type="date"
            required
            value={form.startDate}
            onChange={(e) => update('startDate', e.target.value)}
          />
          <Input
            label="تاريخ الانتهاء (اختياري)"
            type="date"
            value={form.endDate ?? ''}
            onChange={(e) => update('endDate', e.target.value || null)}
          />
        </div>
      </form>
    </Modal>
  );
}
