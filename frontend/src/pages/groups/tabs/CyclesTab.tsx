import { useState } from 'react';
import toast from 'react-hot-toast';
import { RefreshCw, Sparkles } from 'lucide-react';
import { Badge } from '../../../components/ui/Card';
import { Button } from '../../../components/ui/Button';
import { Select } from '../../../components/ui/Input';
import { Table, type Column } from '../../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, Spinner, ConfirmDialog } from '../../../components/ui/Feedback';
import { useGenerateCycles, useGroupCycles } from '../../../hooks/useCycles';
import { getErrorMessage } from '../../../lib/api';
import { cycleStatusLabels, cycleStatusTone, formatCurrency, formatDate, fullName } from '../../../lib/utils';
import type { GroupCycleResponse, GroupCycleStatus } from '../../../lib/types';

export function CyclesTab({ groupId }: { groupId: string }) {
  const [pageNumber, setPageNumber] = useState(1);
  const [status, setStatus] = useState<GroupCycleStatus | ''>('');
  const [confirmGenerate, setConfirmGenerate] = useState(false);

  const { data, isLoading, isError, error, refetch } = useGroupCycles(groupId, {
    pageNumber,
    pageSize: 10,
    status: status || undefined,
  });
  const generateCycles = useGenerateCycles(groupId);

  const columns: Column<GroupCycleResponse>[] = [
    { header: 'الدورة', cell: (c) => <span className="font-semibold">#{c.cycleNumber}</span> },
    { header: 'المستفيد', cell: (c) => fullName(c.beneficiaryFirstName, c.beneficiaryLastName) },
    { header: 'تاريخ البدء', cell: (c) => formatDate(c.startDate) },
    { header: 'تاريخ الاستحقاق', cell: (c) => formatDate(c.dueDate) },
    { header: 'قيمة المستحق', cell: (c) => formatCurrency(c.expectedPayoutAmount) },
    { header: 'الحالة', cell: (c) => <Badge tone={cycleStatusTone(c.status)}>{cycleStatusLabels[c.status]}</Badge> },
  ];

  function handleGenerate() {
    generateCycles.mutate(undefined, {
      onSuccess: () => {
        toast.success('تم توليد الدورات والأقساط بنجاح');
        setConfirmGenerate(false);
      },
      onError: (err) => {
        toast.error(getErrorMessage(err));
        setConfirmGenerate(false);
      },
    });
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <Select
          placeholder="كل الحالات"
          className="max-w-[180px]"
          value={status}
          onChange={(e) => {
            setStatus(e.target.value as GroupCycleStatus | '');
            setPageNumber(1);
          }}
        >
          {Object.entries(cycleStatusLabels).map(([k, v]) => (
            <option key={k} value={k}>
              {v}
            </option>
          ))}
        </Select>
        <Button size="sm" variant="gold" icon={<Sparkles className="size-4" />} onClick={() => setConfirmGenerate(true)}>
          توليد الدورات
        </Button>
      </div>

      {isLoading ? (
        <Spinner />
      ) : isError ? (
        <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
      ) : !data || data.items.length === 0 ? (
        <EmptyState
          icon={<RefreshCw className="size-6 text-nile-500" />}
          title="لسه مفيش دورات متولدة"
          description="لازم يكون عندك عضوين نشطين على الأقل بترتيب قبض كامل، وبعدين تقدر تولّد كل الدورات والأقساط دفعة واحدة."
          action={
            <Button size="sm" variant="gold" icon={<Sparkles className="size-4" />} onClick={() => setConfirmGenerate(true)}>
              توليد الدورات دلوقتي
            </Button>
          }
        />
      ) : (
        <div className="-mx-5 overflow-hidden border-y border-nile-100 dark:border-nile-800 sm:mx-0 sm:rounded-xl sm:border">
          <Table columns={columns} rows={data.items} keyExtractor={(c) => c.id} />
          <Pagination
            pageNumber={data.pageNumber}
            totalPages={data.totalPages}
            totalCount={data.totalCount}
            pageSize={data.pageSize}
            onPageChange={setPageNumber}
          />
        </div>
      )}

      <ConfirmDialog
        open={confirmGenerate}
        onClose={() => setConfirmGenerate(false)}
        onConfirm={handleGenerate}
        title="توليد الدورات والأقساط"
        description="هيتم توليد كل الدورات والأقساط والمستحقات للجمعية دفعة واحدة بناءً على ترتيب القبض الحالي. الإجراء ده بيتم مرة واحدة بس ومينفعش يتكرر."
        confirmLabel="توليد الآن"
        loading={generateCycles.isPending}
      />
    </div>
  );
}
