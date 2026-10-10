import { useState } from 'react';
import { Link } from 'react-router-dom';
import { CreditCard } from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Select } from '../../components/ui/Input';
import { Table, type Column } from '../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, Spinner } from '../../components/ui/Feedback';
import { PayInstallmentModal } from '../../components/payments/PayInstallmentModal';
import { useUpcomingInstallments } from '../../hooks/useInstallments';
import { getErrorMessage } from '../../lib/api';
import { formatCurrency, formatDate, fullName, installmentStatusLabels, installmentStatusTone } from '../../lib/utils';
import type { InstallmentResponse } from '../../lib/types';

const dayOptions = [7, 14, 30];

export default function UpcomingInstallmentsPage() {
  const [pageNumber, setPageNumber] = useState(1);
  const [daysAhead, setDaysAhead] = useState(14);
  const [payingInstallment, setPayingInstallment] = useState<InstallmentResponse | null>(null);
  const { data, isLoading, isError, error, refetch } = useUpcomingInstallments({
    pageNumber,
    pageSize: 15,
    daysAhead,
  });

  const columns: Column<InstallmentResponse>[] = [
    { header: 'العضو', cell: (i) => fullName(i.memberFirstName, i.memberLastName) },
    { header: 'الدورة', cell: (i) => `#${i.cycleNumber}` },
    { header: 'القيمة', cell: (i) => formatCurrency(i.amount) },
    { header: 'تاريخ الاستحقاق', cell: (i) => formatDate(i.dueDate) },
    { header: 'الحالة', cell: (i) => <Badge tone={installmentStatusTone(i.status)}>{installmentStatusLabels[i.status]}</Badge> },
    {
      header: '',
      cell: (i) => (
        <div className="flex items-center gap-3">
          <button
            onClick={() => setPayingInstallment(i)}
            className="flex items-center gap-1 text-xs font-semibold text-info-600 hover:text-info-600/80"
          >
            <CreditCard className="size-3.5" />
            ادفع الآن
          </button>
          <Link to={`/groups/${i.groupId}`} className="text-xs font-semibold text-nile-700 dark:text-sand-200 hover:text-nile-900 dark:hover:text-sand-50">
            عرض الجمعية ←
          </Link>
        </div>
      ),
    },
  ];

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">الأقساط القادمة</h2>
          <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">استعد لمواعيد التحصيل الجاية عبر كل جمعياتك</p>
        </div>
        <Select
          className="max-w-[160px]"
          value={String(daysAhead)}
          onChange={(e) => {
            setDaysAhead(Number(e.target.value));
            setPageNumber(1);
          }}
        >
          {dayOptions.map((d) => (
            <option key={d} value={d}>
              خلال {d} يوم
            </option>
          ))}
        </Select>
      </div>

      <Card>
        {isLoading ? (
          <Spinner />
        ) : isError ? (
          <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState title="مفيش أقساط قادمة قريب" description="جرّب تزود المدة الزمنية." />
        ) : (
          <>
            <Table columns={columns} rows={data.items} keyExtractor={(i) => i.id} />
            <Pagination
              pageNumber={data.pageNumber}
              totalPages={data.totalPages}
              totalCount={data.totalCount}
              pageSize={data.pageSize}
              onPageChange={setPageNumber}
            />
          </>
        )}
      </Card>

      {payingInstallment && (
        <PayInstallmentModal installment={payingInstallment} onClose={() => setPayingInstallment(null)} />
      )}
    </div>
  );
}
