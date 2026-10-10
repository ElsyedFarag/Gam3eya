import { useEffect, useState } from 'react';
import toast from 'react-hot-toast';
import { Eye } from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Select, Textarea } from '../../components/ui/Input';
import { Table, type Column } from '../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, Spinner } from '../../components/ui/Feedback';
import { Modal } from '../../components/ui/Modal';
import { useAdminKycVerifications, useReviewKyc, fetchKycDocumentUrl } from '../../hooks/useKyc';
import { getErrorMessage } from '../../lib/api';
import { formatDate } from '../../lib/utils';
import type { AdminKycVerificationListItem, KycStatusValue } from '../../lib/types';

const statusTone: Record<KycStatusValue, 'neutral' | 'success' | 'warning' | 'danger'> = {
  NotSubmitted: 'neutral',
  Pending: 'warning',
  Approved: 'success',
  Rejected: 'danger',
};

const statusLabel: Record<KycStatusValue, string> = {
  NotSubmitted: 'لم يتم التوثيق',
  Pending: 'قيد المراجعة',
  Approved: 'مقبول',
  Rejected: 'مرفوض',
};

/**
 * Back-office review queue for national-ID submissions (see
 * KycController/AdminController on the backend). Restricted server-side
 * to SuperAdmin/Admin - the two document images are fetched as
 * authenticated blob URLs (see fetchKycDocumentUrl), never as plain
 * <img src> links, since GetKycDocumentQuery requires a valid session
 * either way.
 */
export default function AdminKycPage() {
  const [pageNumber, setPageNumber] = useState(1);
  const [status, setStatus] = useState<KycStatusValue>('Pending');
  const [reviewTarget, setReviewTarget] = useState<AdminKycVerificationListItem | null>(null);

  const { data, isLoading, isError, error, refetch } = useAdminKycVerifications(status, pageNumber);

  const columns: Column<AdminKycVerificationListItem>[] = [
    {
      header: 'المستخدم',
      cell: (k) => (
        <div>
          <p className="font-medium text-nile-950 dark:text-sand-50">{k.userFullName}</p>
          <p className="text-xs text-nile-700/50 dark:text-sand-200/50">{k.userEmail}</p>
        </div>
      ),
    },
    { header: 'الاسم على البطاقة', cell: (k) => k.fullNameOnId ?? '—' },
    { header: 'تاريخ الإرسال', cell: (k) => formatDate(k.submittedAt) },
    {
      header: 'الحالة',
      cell: (k) => <Badge tone={statusTone[k.status]}>{statusLabel[k.status]}</Badge>,
    },
    {
      header: '',
      cell: (k) => (
        <Button variant="outline" size="sm" icon={<Eye className="size-3.5" />} onClick={() => setReviewTarget(k)}>
          مراجعة
        </Button>
      ),
    },
  ];

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">توثيق الهوية (KYC)</h1>
        <Select
          value={status}
          onChange={(e) => {
            setStatus(e.target.value as KycStatusValue);
            setPageNumber(1);
          }}
          className="w-auto"
        >
          <option value="Pending">قيد المراجعة</option>
          <option value="Approved">مقبول</option>
          <option value="Rejected">مرفوض</option>
        </Select>
      </div>

      <Card>
        {isLoading ? (
          <Spinner />
        ) : isError ? (
          <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState title="لا توجد طلبات" description="لا توجد طلبات توثيق هوية بهذه الحالة حاليًا." />
        ) : (
          <>
            <Table columns={columns} rows={data.items} keyExtractor={(k) => k.id} />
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
        <KycReviewModal
          item={reviewTarget}
          onClose={() => setReviewTarget(null)}
          onReviewed={() => setReviewTarget(null)}
        />
      )}
    </div>
  );
}

function KycReviewModal({
  item,
  onClose,
  onReviewed,
}: {
  item: AdminKycVerificationListItem;
  onClose: () => void;
  onReviewed: () => void;
}) {
  const [frontUrl, setFrontUrl] = useState<string | null>(null);
  const [backUrl, setBackUrl] = useState<string | null>(null);
  const [rejectionReason, setRejectionReason] = useState('');
  const reviewKyc = useReviewKyc();

  useEffect(() => {
    let frontObjectUrl: string | null = null;
    let backObjectUrl: string | null = null;

    Promise.all([fetchKycDocumentUrl(item.id, 'front'), fetchKycDocumentUrl(item.id, 'back')])
      .then(([f, b]) => {
        frontObjectUrl = f;
        backObjectUrl = b;
        setFrontUrl(f);
        setBackUrl(b);
      })
      .catch((err) => toast.error(getErrorMessage(err)));

    // Object URLs hold a reference to the underlying blob in memory
    // until explicitly revoked - without this cleanup, opening several
    // review modals in one session would leak memory for as long as the
    // tab stays open.
    return () => {
      if (frontObjectUrl) window.URL.revokeObjectURL(frontObjectUrl);
      if (backObjectUrl) window.URL.revokeObjectURL(backObjectUrl);
    };
  }, [item.id]);

  function handleReview(approved: boolean) {
    if (!approved && !rejectionReason.trim()) {
      toast.error('يرجى كتابة سبب الرفض');
      return;
    }

    reviewKyc.mutate(
      { verificationId: item.id, approved, rejectionReason: rejectionReason || undefined },
      {
        onSuccess: () => {
          toast.success(approved ? 'تم قبول الطلب' : 'تم رفض الطلب');
          onReviewed();
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <Modal
      open
      onClose={onClose}
      title={`مراجعة توثيق: ${item.userFullName}`}
      subtitle={item.userEmail}
      size="lg"
      footer={
        <>
          <Button variant="outline" onClick={onClose}>
            إلغاء
          </Button>
          <Button variant="danger" loading={reviewKyc.isPending} onClick={() => handleReview(false)}>
            رفض
          </Button>
          <Button variant="primary" loading={reviewKyc.isPending} onClick={() => handleReview(true)}>
            قبول
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        {item.fullNameOnId && (
          <p className="text-sm text-nile-700/70 dark:text-sand-200/70">
            الاسم المُدخل على البطاقة: <span className="font-medium text-nile-900 dark:text-sand-100">{item.fullNameOnId}</span>
          </p>
        )}

        <div className="grid grid-cols-2 gap-3">
          <DocumentPreview label="الوجه الأمامي" url={frontUrl} />
          <DocumentPreview label="الوجه الخلفي" url={backUrl} />
        </div>

        <Textarea
          label="سبب الرفض (مطلوب فقط عند الرفض)"
          value={rejectionReason}
          onChange={(e) => setRejectionReason(e.target.value)}
          placeholder="مثال: الصورة غير واضحة، البيانات غير متطابقة..."
        />
      </div>
    </Modal>
  );
}

function DocumentPreview({ label, url }: { label: string; url: string | null }) {
  return (
    <div>
      <p className="mb-1.5 text-xs font-medium text-nile-700/60 dark:text-sand-200/60">{label}</p>
      <div className="flex aspect-[3/2] items-center justify-center overflow-hidden rounded-xl border border-nile-100 bg-sand-50 dark:border-nile-800 dark:bg-nile-950">
        {url ? (
          <img src={url} alt={label} className="size-full object-contain" />
        ) : (
          <Spinner label="" />
        )}
      </div>
    </div>
  );
}
