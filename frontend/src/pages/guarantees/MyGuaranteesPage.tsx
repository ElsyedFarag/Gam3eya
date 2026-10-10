import { useState } from 'react';
import toast from 'react-hot-toast';
import { Check, Shield, ShieldOff, X } from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { EmptyState, ErrorState, Spinner, ConfirmDialog } from '../../components/ui/Feedback';
import { Input } from '../../components/ui/Input';
import { Modal } from '../../components/ui/Modal';
import {
  useMyGuarantees,
  useMyGuarantorRequests,
  useRespondToGuarantorRequest,
  useRevokeGuarantor,
} from '../../hooks/useGuarantors';
import { getErrorMessage } from '../../lib/api';
import { formatDate, guarantorStatusLabels, guarantorStatusTone } from '../../lib/utils';
import type { GuarantorResponse } from '../../lib/types';

export default function MyGuaranteesPage() {
  const requests = useMyGuarantorRequests();
  const guarantees = useMyGuarantees();
  const respond = useRespondToGuarantorRequest();
  const revoke = useRevokeGuarantor();

  // respond is one shared mutation instance for every request card on
  // this page, so respond.isPending alone can't tell which specific
  // request's "قبول" button was actually clicked - see the identical
  // issue (and same fix) in MyInvitationsPage.
  const [processingRequestId, setProcessingRequestId] = useState<string | null>(null);

  const [rejectTarget, setRejectTarget] = useState<GuarantorResponse | null>(null);
  const [rejectReason, setRejectReason] = useState('');
  const [revokeTarget, setRevokeTarget] = useState<GuarantorResponse | null>(null);

  return (
    <div className="space-y-8">
      <div>
        <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">الضمانات</h2>
        <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">طلبات الضمان الموجّهة ليك، والأعضاء اللي إنت ضامنهم حاليًا</p>
      </div>

      <section className="space-y-3">
        <h3 className="text-sm font-bold text-nile-900 dark:text-sand-100">طلبات موجّهة ليك</h3>
        {requests.isLoading ? (
          <Spinner />
        ) : requests.isError ? (
          <ErrorState message={getErrorMessage(requests.error)} onRetry={requests.refetch} />
        ) : !requests.data || requests.data.length === 0 ? (
          <Card>
            <EmptyState
              icon={<Shield className="size-6 text-nile-500" />}
              title="مفيش طلبات ضمان لسه"
              description="هتظهر هنا أي طلبات تكون فيها ضامن لعضو في جمعية."
            />
          </Card>
        ) : (
          <div className="space-y-3">
            {requests.data.map((g) => (
              <Card key={g.id} className="flex flex-wrap items-center justify-between gap-4 p-4">
                <div>
                  <p className="font-semibold text-nile-950 dark:text-sand-50">
                    طلب من {g.requestedByName} أن تكون ضامنًا لـ {g.memberName}
                  </p>
                  <p className="mt-1 text-xs text-nile-700/50 dark:text-sand-200/50">
                    في جمعية "{g.groupName}" · {formatDate(g.createdAt)}
                  </p>
                </div>
                <div className="flex gap-2">
                  <Button
                    size="sm"
                    icon={<Check className="size-4" />}
                    loading={respond.isPending && processingRequestId === g.id}
                    disabled={respond.isPending}
                    onClick={() => {
                      setProcessingRequestId(g.id);
                      respond.mutate(
                        { id: g.id, accept: true },
                        {
                          onSuccess: () => toast.success('تم قبول طلب الضمان'),
                          onError: (err) => toast.error(getErrorMessage(err)),
                          onSettled: () => setProcessingRequestId(null),
                        },
                      );
                    }}
                  >
                    قبول
                  </Button>
                  <Button
                    size="sm"
                    variant="outline"
                    icon={<X className="size-4" />}
                    disabled={respond.isPending}
                    onClick={() => setRejectTarget(g)}
                  >
                    رفض
                  </Button>
                </div>
              </Card>
            ))}
          </div>
        )}
      </section>

      <section className="space-y-3">
        <h3 className="text-sm font-bold text-nile-900 dark:text-sand-100">أنت ضامن حاليًا لـ</h3>
        {guarantees.isLoading ? (
          <Spinner />
        ) : guarantees.isError ? (
          <ErrorState message={getErrorMessage(guarantees.error)} onRetry={guarantees.refetch} />
        ) : !guarantees.data || guarantees.data.length === 0 ? (
          <Card>
            <EmptyState
              icon={<Shield className="size-6 text-nile-500" />}
              title="لسه مش ضامن حد"
              description="لما تقبل طلب ضمان، هيظهر هنا."
            />
          </Card>
        ) : (
          <div className="space-y-3">
            {guarantees.data.map((g) => (
              <Card key={g.id} className="flex flex-wrap items-center justify-between gap-4 p-4">
                <div>
                  <div className="flex items-center gap-2">
                    <p className="font-semibold text-nile-950 dark:text-sand-50">{g.memberName}</p>
                    <Badge tone={guarantorStatusTone(g.status)}>{guarantorStatusLabels[g.status]}</Badge>
                  </div>
                  <p className="mt-1 text-xs text-nile-700/50 dark:text-sand-200/50">
                    في جمعية "{g.groupName}" · ضامن منذ {formatDate(g.respondedAt)}
                  </p>
                </div>
                <Button
                  size="sm"
                  variant="danger"
                  icon={<ShieldOff className="size-4" />}
                  onClick={() => setRevokeTarget(g)}
                >
                  إلغاء الضمان
                </Button>
              </Card>
            ))}
          </div>
        )}
      </section>

      <Modal
        open={!!rejectTarget}
        onClose={() => {
          setRejectTarget(null);
          setRejectReason('');
        }}
        title="رفض طلب الضمان"
        footer={
          <>
            <Button variant="outline" onClick={() => setRejectTarget(null)}>
              تراجع
            </Button>
            <Button
              variant="danger"
              loading={respond.isPending}
              onClick={() =>
                rejectTarget &&
                respond.mutate(
                  { id: rejectTarget.id, accept: false, rejectionReason: rejectReason || undefined },
                  {
                    onSuccess: () => {
                      toast.success('تم رفض طلب الضمان');
                      setRejectTarget(null);
                      setRejectReason('');
                    },
                    onError: (err) => toast.error(getErrorMessage(err)),
                  },
                )
              }
            >
              تأكيد الرفض
            </Button>
          </>
        }
      >
        <Input
          label="سبب الرفض (اختياري)"
          value={rejectReason}
          onChange={(e) => setRejectReason(e.target.value)}
          placeholder="مش قادر أضمن حد تاني حاليًا..."
        />
      </Modal>

      <ConfirmDialog
        open={!!revokeTarget}
        onClose={() => setRevokeTarget(null)}
        onConfirm={() =>
          revokeTarget &&
          revoke.mutate(
            { id: revokeTarget.id },
            {
              onSuccess: () => {
                toast.success('تم إلغاء الضمان');
                setRevokeTarget(null);
              },
              onError: (err) => toast.error(getErrorMessage(err)),
            },
          )
        }
        title="إلغاء الضمان"
        description={revokeTarget ? `متأكد إنك عايز تلغي ضمانك لـ ${revokeTarget.memberName}؟` : ''}
        danger
        loading={revoke.isPending}
      />
    </div>
  );
}
