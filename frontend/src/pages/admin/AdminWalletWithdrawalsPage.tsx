import { useState } from 'react';
import toast from 'react-hot-toast';
import { Check, X } from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Select, Textarea } from '../../components/ui/Input';
import { Table, type Column } from '../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, Spinner } from '../../components/ui/Feedback';
import { Modal } from '../../components/ui/Modal';
import { useAdminWalletWithdrawals, useReviewWalletWithdrawal } from '../../hooks/useWallet';
import { getErrorMessage } from '../../lib/api';
import { formatDate } from '../../lib/utils';
import type { AdminWalletWithdrawalListItem, WalletWithdrawalStatusValue, WithdrawalMethod } from '../../lib/types';

const statusTone: Record<WalletWithdrawalStatusValue, 'warning' | 'success' | 'danger'> = {
  Pending: 'warning',
  Completed: 'success',
  Rejected: 'danger',
};

const statusLabel: Record<WalletWithdrawalStatusValue, string> = {
  Pending: 'قيد المراجعة',
  Completed: 'مكتمل',
  Rejected: 'مرفوض',
};

// Matches Gam3eya.Domain.Enums.WithdrawalMethod / WalletPage's own copy of
// this label set - kept here too since the admin list is a different page.
const withdrawalMethodLabel: Record<WithdrawalMethod, string> = {
  PayPal: 'PayPal - باي بال',
  MobileWallet: 'فودافون كاش / أورنج كاش / محفظة أخرى',
  InstapayPhone: 'Instapay - برقم الهاتف',
  InstapayLink: 'Instapay - برابط الدفع',
};

/**
 * Every request here already debited the member's wallet the moment
 * they submitted it (see RequestWalletWithdrawalCommand) - "Completed"
 * just records that the admin sent the money externally (bank transfer/
 * Vodafone Cash) and did nothing to the wallet itself; "Rejected"
 * refunds it back. Nothing here transfers money automatically - that
 * still happens outside this app, same as CashPaymentRequest confirmations.
 */
export default function AdminWalletWithdrawalsPage() {
  const [pageNumber, setPageNumber] = useState(1);
  const [status, setStatus] = useState<WalletWithdrawalStatusValue>('Pending');
  const [reviewTarget, setReviewTarget] = useState<AdminWalletWithdrawalListItem | null>(null);

  const { data, isLoading, isError, error, refetch } = useAdminWalletWithdrawals(status, pageNumber);

  const columns: Column<AdminWalletWithdrawalListItem>[] = [
    {
      header: 'المستخدم',
      cell: (w) => (
        <div>
          <p className="font-medium text-nile-950 dark:text-sand-50">{w.userFullName}</p>
          <p className="text-xs text-nile-700/50 dark:text-sand-200/50">{w.userEmail}</p>
        </div>
      ),
    },
    { header: 'القيمة', cell: (w) => w.amount.toLocaleString('ar-EG') },
    { header: 'وسيلة السحب', cell: (w) => withdrawalMethodLabel[w.method] },
    { header: 'وجهة التحويل', cell: (w) => w.destination },
    { header: 'تاريخ الطلب', cell: (w) => formatDate(w.createdAt) },
    { header: 'الحالة', cell: (w) => <Badge tone={statusTone[w.status]}>{statusLabel[w.status]}</Badge> },
    {
      header: '',
      cell: (w) =>
        w.status === 'Pending' ? (
          <Button variant="outline" size="sm" onClick={() => setReviewTarget(w)}>
            مراجعة
          </Button>
        ) : null,
    },
  ];

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">طلبات سحب المحفظة</h1>
        <Select
          value={status}
          onChange={(e) => {
            setStatus(e.target.value as WalletWithdrawalStatusValue);
            setPageNumber(1);
          }}
          className="w-auto"
        >
          <option value="Pending">قيد المراجعة</option>
          <option value="Completed">مكتمل</option>
          <option value="Rejected">مرفوض</option>
        </Select>
      </div>

      <Card>
        {isLoading ? (
          <Spinner />
        ) : isError ? (
          <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState title="لا توجد طلبات" description="لا توجد طلبات سحب بهذه الحالة حاليًا." />
        ) : (
          <>
            <Table columns={columns} rows={data.items} keyExtractor={(w) => w.id} />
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

      {reviewTarget && (
        <ReviewModal item={reviewTarget} onClose={() => setReviewTarget(null)} />
      )}
    </div>
  );
}

function ReviewModal({ item, onClose }: { item: AdminWalletWithdrawalListItem; onClose: () => void }) {
  const [rejectionReason, setRejectionReason] = useState('');
  const reviewWithdrawal = useReviewWalletWithdrawal();

  function handleReview(approved: boolean) {
    if (!approved && !rejectionReason.trim()) {
      toast.error('يرجى كتابة سبب الرفض');
      return;
    }

    reviewWithdrawal.mutate(
      { withdrawalId: item.id, approved, rejectionReason: rejectionReason || undefined },
      {
        onSuccess: () => {
          toast.success(approved ? 'تم تأكيد تنفيذ السحب' : 'تم رفض الطلب واسترداد الرصيد');
          onClose();
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <Modal
      open
      onClose={onClose}
      title={`مراجعة طلب سحب: ${item.userFullName}`}
      subtitle={item.userEmail}
      footer={
        <>
          <Button variant="outline" onClick={onClose}>
            إلغاء
          </Button>
          <Button variant="danger" icon={<X className="size-3.5" />} loading={reviewWithdrawal.isPending} onClick={() => handleReview(false)}>
            رفض واسترداد
          </Button>
          <Button variant="primary" icon={<Check className="size-3.5" />} loading={reviewWithdrawal.isPending} onClick={() => handleReview(true)}>
            تأكيد التحويل
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        <div className="rounded-xl border border-nile-100 p-4 text-sm dark:border-nile-800">
          <p className="text-nile-700/60 dark:text-sand-200/60">القيمة المطلوب تحويلها</p>
          <p className="mt-1 font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">
            {item.amount.toLocaleString('ar-EG')}
          </p>
          <p className="mt-3 text-nile-700/60 dark:text-sand-200/60">وسيلة السحب</p>
          <p className="mt-1 font-medium text-nile-900 dark:text-sand-100">{withdrawalMethodLabel[item.method]}</p>
          <p className="mt-3 text-nile-700/60 dark:text-sand-200/60">وجهة التحويل</p>
          <p className="mt-1 font-medium text-nile-900 dark:text-sand-100">{item.destination}</p>
        </div>

        <p className="text-xs text-nile-700/60 dark:text-sand-200/60">
          "تأكيد التحويل" يعني إنك حوّلت المبلغ فعليًا خارج المنصة (بنكي/فودافون كاش). "رفض" هيرجع المبلغ لرصيد محفظة المستخدم تلقائيًا.
        </p>

        <Textarea
          label="سبب الرفض (مطلوب فقط عند الرفض)"
          value={rejectionReason}
          onChange={(e) => setRejectionReason(e.target.value)}
        />
      </div>
    </Modal>
  );
}
