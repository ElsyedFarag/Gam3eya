import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Search } from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Input, Select } from '../../components/ui/Input';
import { Table, type Column } from '../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, Spinner } from '../../components/ui/Feedback';
import { useAdminGroups } from '../../hooks/useAdmin';
import { getErrorMessage } from '../../lib/api';
import { formatCurrency, formatDate, frequencyLabels, groupStatusLabels, groupStatusTone } from '../../lib/utils';
import type { AdminGroupListItem, GroupStatus, Frequency } from '../../lib/types';

/**
 * Every group on the platform, regardless of the caller's own
 * membership - unlike GroupsListPage ("my groups"), this is the
 * back-office view restricted server-side to SuperAdmin/Admin.
 */
export default function AdminGroupsPage() {
  const navigate = useNavigate();
  const [pageNumber, setPageNumber] = useState(1);
  const [search, setSearch] = useState('');
  const [status, setStatus] = useState<GroupStatus | ''>('');

  const { data, isLoading, isError, error, refetch } = useAdminGroups({
    pageNumber,
    pageSize: 20,
    search: search || undefined,
    status: status || undefined,
  });

  const columns: Column<AdminGroupListItem>[] = [
    { header: 'اسم الجمعية', cell: (g) => <span className="font-medium text-nile-950 dark:text-sand-50">{g.name}</span> },
    { header: 'المالك', cell: (g) => g.ownerName ?? '—' },
    { header: 'الاشتراك', cell: (g) => formatCurrency(g.contributionAmount, g.currency) },
    { header: 'التكرار', cell: (g) => frequencyLabels[g.frequency as Frequency] ?? g.frequency },
    { header: 'الأعضاء', cell: (g) => g.membersCount },
    {
      header: 'الحالة',
      cell: (g) => <Badge tone={groupStatusTone(g.status as GroupStatus)}>{groupStatusLabels[g.status as GroupStatus] ?? g.status}</Badge>,
    },
    { header: 'تاريخ البدء', cell: (g) => formatDate(g.startDate) },
  ];

  return (
    <div className="space-y-5">
      <div>
        <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">كل الجمعيات</h2>
        <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">كل جمعية على المنصة، بغض النظر عن عضويتك فيها</p>
      </div>

      <Card className="p-4">
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
          <Input
            className="sm:col-span-2"
            icon={<Search className="size-4" />}
            placeholder="بحث باسم الجمعية"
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
        </div>
      </Card>

      <Card>
        {isLoading ? (
          <Spinner />
        ) : isError ? (
          <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState title="مفيش جمعيات مطابقة" />
        ) : (
          <>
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
          </>
        )}
      </Card>
    </div>
  );
}
