import { useState } from 'react';
import toast from 'react-hot-toast';
import { Check, X } from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Select, Textarea } from '../../components/ui/Input';
import { Table, type Column } from '../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, Spinner } from '../../components/ui/Feedback';
import { Modal } from '../../components/ui/Modal';
import { useAdminInstaPayTopUps, useReviewInstaPayTopUp } from '../../hooks/useWallet';
import { getErrorMessage } from '../../lib/api';
import { formatDate } from '../../lib/utils';
import { formatMoney } from '../../components/wallet/walletFormat';
import type { AdminInstaPayTopUpItem, WalletTopUpStatusValue } from '../../lib/types';

const statusTone: Record<WalletTopUpStatusValue, 'warning' | 'success' | 'danger' | 'info'> = {
  UnderReview: 'warning',
  Pending: 'info',
  Completed: 'success',
  Failed: 'danger',
};

const statusLabel: Record<WalletTopUpStatusValue, string> = {
  UnderReview: 'بانتظار التحقق',
  Pending: 'لم يرسل الرقم المرجعي',
  Completed: 'تم الشحن',
  Failed: 'مرفوض / منتهي',
};

/**
 * Manual InstaPay top-ups. Approving credits the member's wallet with the exact top-up
 * amount, so only approve after you have seen THIS transfer (this reference, this amount)
 * arrive in the receiving InstaPay account.
 */
export default function AdminInstaPayTopUpsPage() {
  const [pageNumber, setPageNumber] = useState(1);
  const [status, setStatus] = useState<WalletTopUpStatusValue>('UnderReview');
  const [reviewTarget, setReviewTarget] = useState<AdminInstaPayTopUpItem | null>(null);

  const { data, isLoading, isError, error, refetch } = useAdminInstaPayTopUps(status, pageNumber);

  const columns: Column<AdminInstaPayTopUpItem>[] = [
    {
      header: 'المستخدم',
      cell: (t) => (
        <div>
          <p className="font-medium text-nile-950 dark:text-sand-50">{t.userFullName}</p>
          <p className="text-xs text-nile-700/50 dark:text-sand-200/50">{t.userEmail}</p>
        </div>
      ),
    },
    { header: 'القيمة', cell: (t) => formatMoney(t.amount) },
    {
      header: 'الرقم المرجعي',
      cell: (t) => (t.referenceNumber ? <bdi dir="ltr" className="font-mono text-xs">{t.referenceNumber}</bdi> : '-'),
    },
    { header: 'تاريخ الطلب', cell: (t) => formatDate(t.createdAt) },
    { header: 'الحالة', cell: (t) => <Badge tone={statusTone[t.status]}>{statusLabel[t.status]}</Badge> },
    {
      header: '',
      cell: (t) =>
        t.status === 'UnderReview' ? (
          <Button variant="outline" size="sm" onClick={() => setReviewTarget(t)}>
            مراجعة
          </Button>
        ) : t.status === 'Failed' && t.failureReason ? (
          <span className="text-xs text-nile-700/60 dark:text-sand-200/60">{t.failureReason}</span>
        ) : null,
    },
  ];

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">شحن المحفظة (إنستاباي)</h1>
        <Select
          value={status}
          onChange={(e) => {
            setStatus(e.target.value as WalletTopUpStatusValue);
            setPageNumber(1);
          }}
          className="w-auto"
        >
          <option value="UnderReview">بانتظار التحقق</option>
          <option value="Completed">تم الشحن</option>
          <option value="Failed">مرفوض / منتهي</option>
          <option value="Pending">لم يرسل الرقم المرجعي</option>
        </Select>
      </div>

      <Card>
        {isLoading ? (
          <Spinner />
        ) : isError ? (
          <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState title="لا توجد طلبات" description="لا توجد طلبات شحن إنستاباي بهذه الحالة حاليًا." />
        ) : (
          <>
            <Table columns={columns} rows={data.items} keyExtractor={(t) => t.id} />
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

      {reviewTarget && <ReviewModal item={reviewTarget} onClose={() => setReviewTarget(null)} />}
    </div>
  );
}

function ReviewModal({ item, onClose }: { item: AdminInstaPayTopUpItem; onClose: () => void }) {
  const [rejectionReason, setRejectionReason] = useState('');
  const review = useReviewInstaPayTopUp();

  function handleReview(approved: boolean) {
    if (!approved && !rejectionReason.trim()) {
      toast.error('يرجى كتابة سبب الرفض');
      return;
    }

    review.mutate(
      { topUpId: item.id, approved, rejectionReason: rejectionReason || undefined },
      {
        onSuccess: () => {
          toast.success(approved ? 'تم تأكيد التحويل وشحن المحفظة' : 'تم رفض الطلب');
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
      title={`مراجعة شحن إنستاباي: ${item.userFullName}`}
      subtitle={item.userEmail}
      footer={
        <>
          <Button variant="outline" onClick={onClose}>
            إلغاء
          </Button>
          <Button variant="danger" icon={<X className="size-3.5" />} loading={review.isPending} onClick={() => handleReview(false)}>
            رفض
          </Button>
          <Button variant="primary" icon={<Check className="size-3.5" />} loading={review.isPending} onClick={() => handleReview(true)}>
            تأكيد وشحن الرصيد
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        <div className="space-y-3 rounded-xl border border-nile-100 p-4 text-sm dark:border-nile-800">
          <div>
            <p className="text-nile-700/60 dark:text-sand-200/60">القيمة المفروض تكون وصلت</p>
            <p className="mt-1 font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">{formatMoney(item.amount)} جنيه</p>
          </div>
          <div>
            <p className="text-nile-700/60 dark:text-sand-200/60">الرقم المرجعي المكتوب</p>
            <bdi dir="ltr" className="mt-1 block break-all font-mono font-semibold text-nile-900 dark:text-sand-100">
              {item.referenceNumber ?? '-'}
            </bdi>
          </div>
        </div>

        <p className="text-xs leading-6 text-nile-700/60 dark:text-sand-200/60">
          "تأكيد" هيضيف <strong>{formatMoney(item.amount)}</strong> لمحفظة المستخدم فورًا، فتأكد من حساب إنستاباي إن تحويلًا بنفس الرقم المرجعي وبنفس المبلغ وصل فعلًا. لو المبلغ مختلف أو التحويل مش موجود، ارفض واكتب السبب.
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
