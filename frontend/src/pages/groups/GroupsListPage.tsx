import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import toast from 'react-hot-toast';
import { Loader2, Plus, Search, Users2 } from 'lucide-react';
import { Card, Badge } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Input, Select } from '../../components/ui/Input';
import { Table, type Column } from '../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, TableSkeleton } from '../../components/ui/Feedback';
import { useCreateGroup, useGroups } from '../../hooks/useGroups';
import { useDebouncedValue } from '../../hooks/useDebouncedValue';
import { getErrorMessage } from '../../lib/api';
import {
  cx,
  formatCurrency,
  formatDate,
  frequencyLabels,
  groupStatusLabels,
  groupStatusTone,
} from '../../lib/utils';
import type { Frequency, GroupResponse, GroupStatus } from '../../lib/types';
import { GroupFormModal } from './GroupFormModal';
import { useAuthStore } from '../../store/authStore';

export default function GroupsListPage() {
  const navigate = useNavigate();
  const [pageNumber, setPageNumber] = useState(1);
  const [search, setSearch] = useState('');
  const [status, setStatus] = useState<GroupStatus | ''>('');
  const [frequency, setFrequency] = useState<Frequency | ''>('');
  const [createOpen, setCreateOpen] = useState(false);
  const isGlobalAdmin = useAuthStore((s) => s.isGlobalAdmin());
  const debouncedSearch = useDebouncedValue(search);

  const { data, isLoading, isFetching, isError, error, refetch } = useGroups({
    pageNumber,
    pageSize: 10,
    search: debouncedSearch || undefined,
    status: status || undefined,
    frequency: frequency || undefined,
  });

  const createGroup = useCreateGroup();

  const columns: Column<GroupResponse>[] = [
    {
      header: 'الجمعية',
      cell: (g) => (
        <div>
          <p className="font-semibold text-nile-950 dark:text-sand-50">{g.name}</p>
          {g.description && <p className="mt-0.5 max-w-xs truncate text-xs text-nile-700/50 dark:text-sand-200/50">{g.description}</p>}
        </div>
      ),
    },
    { header: 'قيمة القسط', cell: (g) => formatCurrency(g.contributionAmount, g.currency) },
    { header: 'التكرار', cell: (g) => frequencyLabels[g.frequency] },
    {
      header: 'الأعضاء',
      cell: (g) => (
        <span className="inline-flex items-center gap-1.5">
          <Users2 className="size-3.5 text-nile-700/40 dark:text-sand-200/40" />
          {g.membersCount}
        </span>
      ),
    },
    { header: 'تاريخ البدء', cell: (g) => formatDate(g.startDate) },
    {
      header: 'الحالة',
      cell: (g) => <Badge tone={groupStatusTone(g.status)}>{groupStatusLabels[g.status]}</Badge>,
    },
  ];

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">الجمعيات</h2>
          <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">
            {isGlobalAdmin ? 'كل الجمعيات المسجلة في المنصة' : 'الجمعيات اللي إنت عضو فيها'}
          </p>
        </div>
        <Button icon={<Plus className="size-4" />} onClick={() => setCreateOpen(true)}>
          إنشاء جمعية جديدة
        </Button>
      </div>

      <Card className="p-4">
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
          <Input
            placeholder="ابحث باسم الجمعية..."
            icon={search !== debouncedSearch || (isFetching && !isLoading) ? <Loader2 className="animate-spin" /> : <Search />}
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPageNumber(1);
            }}
          />
          <Select
            placeholder="كل الحالات"
            value={status}
            onChange={(e) => {
              setStatus(e.target.value as GroupStatus | '');
              setPageNumber(1);
            }}
          >
            {Object.entries(groupStatusLabels).map(([k, v]) => (
              <option key={k} value={k}>
                {v}
              </option>
            ))}
          </Select>
          <Select
            placeholder="كل التكرارات"
            value={frequency}
            onChange={(e) => {
              setFrequency(e.target.value as Frequency | '');
              setPageNumber(1);
            }}
          >
            {Object.entries(frequencyLabels).map(([k, v]) => (
              <option key={k} value={k}>
                {v}
              </option>
            ))}
          </Select>
        </div>
      </Card>

      <Card>
        {isLoading ? (
          <TableSkeleton columns={6} />
        ) : isError ? (
          <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState
            title="مفيش جمعيات لسه"
            description="ابدأ بإنشاء أول جمعية وابدأ تضيف الأعضاء والأقساط."
            action={
              <Button size="sm" onClick={() => setCreateOpen(true)} icon={<Plus className="size-4" />}>
                إنشاء جمعية
              </Button>
            }
          />
        ) : (
          <div className={cx('transition-opacity', isFetching && 'opacity-60')}>
            <Table
              columns={columns}
              rows={data.items}
              keyExtractor={(g) => g.id}
              onRowClick={(g) => navigate(`/groups/${g.id}`)}
            />
            <Pagination
              pageNumber={data.pageNumber}
              totalPages={data.totalPages}
              totalCount={data.totalCount}
              pageSize={data.pageSize}
              onPageChange={setPageNumber}
            />
          </div>
        )}
      </Card>

      <GroupFormModal
        open={createOpen}
        onClose={() => setCreateOpen(false)}
        onSubmit={(payload) =>
          createGroup.mutate(payload, {
            onSuccess: (group) => {
              toast.success('تم إنشاء الجمعية بنجاح');
              setCreateOpen(false);
              navigate(`/groups/${group.id}`);
            },
            onError: (err) => toast.error(getErrorMessage(err)),
          })
        }
        loading={createGroup.isPending}
      />
    </div>
  );
}
