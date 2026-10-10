import { useState } from 'react';
import { Badge } from '../../../components/ui/Card';
import { Select } from '../../../components/ui/Input';
import { Table, type Column } from '../../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, Spinner } from '../../../components/ui/Feedback';
import { useGroupInstallments } from '../../../hooks/useInstallments';
import { getErrorMessage } from '../../../lib/api';
import { formatCurrency, formatDate, fullName, installmentStatusLabels, installmentStatusTone } from '../../../lib/utils';
import type { InstallmentResponse, InstallmentStatus } from '../../../lib/types';

export function InstallmentsTab({ groupId }: { groupId: string }) {
  const [pageNumber, setPageNumber] = useState(1);
  const [status, setStatus] = useState<InstallmentStatus | ''>('');

  const { data, isLoading, isError, error, refetch } = useGroupInstallments(groupId, {
    pageNumber,
    pageSize: 10,
    status: status || undefined,
  });

  const columns: Column<InstallmentResponse>[] = [
    { header: 'الدورة', cell: (i) => `#${i.cycleNumber}` },
    { header: 'العضو', cell: (i) => fullName(i.memberFirstName, i.memberLastName) },
    { header: 'القيمة', cell: (i) => formatCurrency(i.amount) },
    { header: 'المدفوع', cell: (i) => formatCurrency(i.paidAmount) },
    {
      header: 'المتبقي',
      cell: (i) => <span className={i.remainingAmount > 0 ? 'font-semibold text-danger-600' : ''}>{formatCurrency(i.remainingAmount)}</span>,
    },
    { header: 'تاريخ الاستحقاق', cell: (i) => formatDate(i.dueDate) },
    {
      header: 'الحالة',
      cell: (i) => <Badge tone={installmentStatusTone(i.status)}>{installmentStatusLabels[i.status]}</Badge>,
    },
  ];

  return (
    <div className="space-y-4">
      <Select
        placeholder="كل الحالات"
        className="max-w-[180px]"
        value={status}
        onChange={(e) => {
          setStatus(e.target.value as InstallmentStatus | '');
          setPageNumber(1);
        }}
      >
        {Object.entries(installmentStatusLabels).map(([k, v]) => (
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
        <EmptyState title="مفيش أقساط لسه" description="الأقساط بتتولد تلقائيًا مع الدورات." />
      ) : (
        <div className="-mx-5 overflow-hidden border-y border-nile-100 dark:border-nile-800 sm:mx-0 sm:rounded-xl sm:border">
          <Table columns={columns} rows={data.items} keyExtractor={(i) => i.id} />
          <Pagination
            pageNumber={data.pageNumber}
            totalPages={data.totalPages}
            totalCount={data.totalCount}
            pageSize={data.pageSize}
            onPageChange={setPageNumber}
          />
        </div>
      )}
    </div>
  );
}
