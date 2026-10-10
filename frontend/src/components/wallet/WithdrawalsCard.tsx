import { Card, CardHeader, Badge } from '../ui/Card';
import { Table, type Column } from '../ui/Table';
import { formatDate } from '../../lib/utils';
import type { WalletWithdrawalItem, WalletWithdrawalStatusValue } from '../../lib/types';
import { formatMoney, maskDestination, withdrawalMethodShortLabel } from './walletFormat';

const statusLabel: Record<WalletWithdrawalStatusValue, string> = {
  Pending: 'قيد المراجعة',
  Completed: 'تم التحويل',
  Rejected: 'مرفوض',
};

const statusTone: Record<WalletWithdrawalStatusValue, 'warning' | 'success' | 'danger'> = {
  Pending: 'warning',
  Completed: 'success',
  Rejected: 'danger',
};

const columns: Column<WalletWithdrawalItem>[] = [
  {
    header: 'الوسيلة',
    cell: (w) => (
      <div>
        <p className="font-medium text-nile-950 dark:text-sand-50">{withdrawalMethodShortLabel[w.method]}</p>
        <p dir="ltr" className="text-right text-xs text-nile-700/50 dark:text-sand-200/50">
          {maskDestination(w.method, w.destination)}
        </p>
      </div>
    ),
  },
  { header: 'القيمة', cell: (w) => formatMoney(w.amount) },
  {
    header: 'الحالة',
    cell: (w) => (
      <div>
        <Badge tone={statusTone[w.status]}>{statusLabel[w.status]}</Badge>
        {w.status === 'Rejected' && w.rejectionReason && (
          <p className="mt-1 max-w-56 text-xs text-nile-700/60 dark:text-sand-200/60">{w.rejectionReason}</p>
        )}
      </div>
    ),
  },
  { header: 'التاريخ', cell: (w) => formatDate(w.createdAt) },
];

/** The member's own latest withdrawal requests - shows where the reserved balance is. */
export function WithdrawalsCard({ items }: { items: WalletWithdrawalItem[] }) {
  if (items.length === 0) return null;

  return (
    <Card>
      <CardHeader title="طلبات السحب" subtitle="آخر طلبات السحب. الطلبات قيد المراجعة هي اللي بتظهر كرصيد محجوز." />
      <Table columns={columns} rows={items} keyExtractor={(w) => w.id} />
    </Card>
  );
}
