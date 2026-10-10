import { useState } from 'react';
import { Link } from 'react-router-dom';
import { CreditCard } from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Table, type Column } from '../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, Spinner } from '../../components/ui/Feedback';
import { PayInstallmentModal } from '../../components/payments/PayInstallmentModal';
import { useOverdueInstallments } from '../../hooks/useInstallments';
import { getErrorMessage } from '../../lib/api';
import { formatCurrency, formatDate, fullName, installmentStatusLabels, installmentStatusTone } from '../../lib/utils';
import type { InstallmentResponse } from '../../lib/types';

export default function OverdueInstallmentsPage() {
  const [pageNumber, setPageNumber] = useState(1);
  const [payingInstallment, setPayingInstallment] = useState<InstallmentResponse | null>(null);
  const { data, isLoading, isError, error, refetch } = useOverdueInstallments({ pageNumber, pageSize: 15 });

  const columns: Column<InstallmentResponse>[] = [
    { header: 'العضو', cell: (i) => fullName(i.memberFirstName, i.memberLastName) },
    { header: 'الدورة', cell: (i) => `#${i.cycleNumber}` },
    { header: 'القيمة', cell: (i) => formatCurrency(i.amount) },
    { header: 'المتبقي', cell: (i) => <span className="font-semibold text-danger-600">{formatCurrency(i.remainingAmount)}</span> },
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
      <div>
        <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">الأقساط المتأخرة</h2>
        <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">كل الأقساط المتأخر سدادها عبر كل جمعياتك</p>
      </div>

      <Card>
        {isLoading ? (
          <Spinner />
        ) : isError ? (
          <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState title="مفيش أقساط متأخرة 🎉" description="كل الأعضاء ملتزمين بمواعيد السداد." />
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
