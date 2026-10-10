import { useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import toast from 'react-hot-toast';
import { Check, Mail, X } from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Select } from '../../components/ui/Input';
import { EmptyState, ErrorState, Pagination, Spinner } from '../../components/ui/Feedback';
import { useAcceptInvitation, useMyInvitations, useRejectInvitation } from '../../hooks/useInvitations';
import { getErrorMessage } from '../../lib/api';
import { formatDateTime, invitationStatusLabels, invitationStatusTone } from '../../lib/utils';
import type { InvitationStatus } from '../../lib/types';

// How many invitations to search through when someone arrives via a
// magic link (?token=..) from the invitation email. The regular list
// below stays paginated at 10/page, so a token for an older invitation
// buried past page 1 wouldn't otherwise be found client-side.
const MAGIC_LINK_LOOKUP_PAGE_SIZE = 100;

export default function MyInvitationsPage() {
  const [pageNumber, setPageNumber] = useState(1);
  const [status, setStatus] = useState<InvitationStatus | ''>('');
  const { data, isLoading, isError, error, refetch } = useMyInvitations({
    pageNumber,
    pageSize: 10,
    status: status || undefined,
  });

  const accept = useAcceptInvitation();
  const reject = useRejectInvitation();
  // useAcceptInvitation/useRejectInvitation are each a single shared
  // mutation instance for the whole page, so their own .isPending is true
  // while ANY row's request is in flight - not just the one that was
  // clicked. Tracking which specific invitation is being acted on here
  // keeps the loading spinner (and the temporary double-click guard it
  // implies) scoped to that one row instead of lighting up every pending
  // invitation's buttons at once.
  const [processingToken, setProcessingToken] = useState<string | null>(null);

  // Support opening this page from the "عرض الدعوة" link in the
  // invitation email, e.g. /invitations?token=abc123. There's no
  // "get invitation by token" endpoint, so we look it up in a wider,
  // unfiltered fetch and surface it in a dedicated banner regardless of
  // whatever page/status filter the regular list below is on.
  const [searchParams, setSearchParams] = useSearchParams();
  const linkToken = searchParams.get('token');

  const { data: linkedInvitationsData, isLoading: isLinkLookupLoading } = useMyInvitations({
    pageNumber: 1,
    pageSize: MAGIC_LINK_LOOKUP_PAGE_SIZE,
    enabled: !!linkToken,
  });

  const linkedInvitation = linkToken
    ? linkedInvitationsData?.items.find((inv) => inv.token === linkToken)
    : undefined;

  function dismissLinkBanner() {
    searchParams.delete('token');
    setSearchParams(searchParams, { replace: true });
  }

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">دعواتي</h2>
          <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">دعوات الانضمام اللي وصلتلك من جمعيات مختلفة</p>
        </div>
        <Select
          placeholder="كل الحالات"
          className="max-w-[180px]"
          value={status}
          onChange={(e) => {
            setStatus(e.target.value as InvitationStatus | '');
            setPageNumber(1);
          }}
        >
          {Object.entries(invitationStatusLabels).map(([k, v]) => (
            <option key={k} value={k}>
              {v}
            </option>
          ))}
        </Select>
      </div>

      {linkToken && (
        <Card className="border-nile-300 bg-nile-50 dark:bg-nile-800/60 p-4">
          {isLinkLookupLoading ? (
            <div className="flex items-center gap-2 text-sm text-nile-700/70 dark:text-sand-200/70">
              <Spinner /> جاري تحميل الدعوة من اللينك...
            </div>
          ) : linkedInvitation ? (
            <div className="flex flex-wrap items-center justify-between gap-4">
              <div>
                <div className="flex items-center gap-2">
                  <Mail className="size-4 text-nile-600" />
                  <p className="font-semibold text-nile-950 dark:text-sand-50">دعوة للانضمام إلى "{linkedInvitation.groupName}"</p>
                  <Badge tone={invitationStatusTone(linkedInvitation.status)}>
                    {invitationStatusLabels[linkedInvitation.status]}
                  </Badge>
                </div>
                <p className="mt-1 text-xs text-nile-700/50 dark:text-sand-200/50">تنتهي {formatDateTime(linkedInvitation.expiresAt)}</p>
              </div>
              {linkedInvitation.status === 'Pending' ? (
                <div className="flex gap-2">
                  <Button
                    size="sm"
                    icon={<Check className="size-4" />}
                    loading={accept.isPending && processingToken === linkToken}
                    disabled={accept.isPending || reject.isPending}
                    onClick={() => {
                      setProcessingToken(linkToken);
                      accept.mutate(linkToken, {
                        onSuccess: () => {
                          toast.success('تم قبول الدعوة والانضمام للجمعية');
                          dismissLinkBanner();
                        },
                        onError: (err) => toast.error(getErrorMessage(err)),
                        onSettled: () => setProcessingToken(null),
                      });
                    }}
                  >
                    قبول
                  </Button>
                  <Button
                    size="sm"
                    variant="outline"
                    icon={<X className="size-4" />}
                    loading={reject.isPending && processingToken === linkToken}
                    disabled={accept.isPending || reject.isPending}
                    onClick={() => {
                      setProcessingToken(linkToken);
                      reject.mutate(linkToken, {
                        onSuccess: () => {
                          toast.success('تم رفض الدعوة');
                          dismissLinkBanner();
                        },
                        onError: (err) => toast.error(getErrorMessage(err)),
                        onSettled: () => setProcessingToken(null),
                      });
                    }}
                  >
                    رفض
                  </Button>
                </div>
              ) : (
                <Button size="sm" variant="outline" onClick={dismissLinkBanner}>
                  حسنًا
                </Button>
              )}
            </div>
          ) : (
            <div className="flex flex-wrap items-center justify-between gap-4">
              <p className="text-sm text-nile-700/70 dark:text-sand-200/70">
                الدعوة دي مش موجودة أو مش موجهالك، ممكن تكون انتهت أو اتقبلت أو اتم رفضها قبل كده.
              </p>
              <Button size="sm" variant="outline" onClick={dismissLinkBanner}>
                إغلاق
              </Button>
            </div>
          )}
        </Card>
      )}

      {isLoading ? (
        <Spinner />
      ) : isError ? (
        <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
      ) : !data || data.items.length === 0 ? (
        <Card>
          <EmptyState icon={<Mail className="size-6 text-nile-500" />} title="مفيش دعوات لسه" description="هتظهر هنا أي دعوة انضمام لجمعية جديدة." />
        </Card>
      ) : (
        <div className="space-y-3">
          {data.items.map((inv) => (
            <Card key={inv.id} className="flex flex-wrap items-center justify-between gap-4 p-4">
              <div>
                <div className="flex items-center gap-2">
                  <p className="font-semibold text-nile-950 dark:text-sand-50">{inv.groupName}</p>
                  <Badge tone={invitationStatusTone(inv.status)}>{invitationStatusLabels[inv.status]}</Badge>
                </div>
                <p className="mt-1 text-xs text-nile-700/50 dark:text-sand-200/50">
                  وصلت {formatDateTime(inv.createdAt)} · تنتهي {formatDateTime(inv.expiresAt)}
                </p>
              </div>
              {inv.status === 'Pending' && (
                <div className="flex gap-2">
                  <Button
                    size="sm"
                    icon={<Check className="size-4" />}
                    loading={accept.isPending && processingToken === inv.token}
                    disabled={accept.isPending || reject.isPending}
                    onClick={() => {
                      setProcessingToken(inv.token);
                      accept.mutate(inv.token, {
                        onSuccess: () => toast.success('تم قبول الدعوة والانضمام للجمعية'),
                        onError: (err) => toast.error(getErrorMessage(err)),
                        onSettled: () => setProcessingToken(null),
                      });
                    }}
                  >
                    قبول
                  </Button>
                  <Button
                    size="sm"
                    variant="outline"
                    icon={<X className="size-4" />}
                    loading={reject.isPending && processingToken === inv.token}
                    disabled={accept.isPending || reject.isPending}
                    onClick={() => {
                      setProcessingToken(inv.token);
                      reject.mutate(inv.token, {
                        onSuccess: () => toast.success('تم رفض الدعوة'),
                        onError: (err) => toast.error(getErrorMessage(err)),
                        onSettled: () => setProcessingToken(null),
                      });
                    }}
                  >
                    رفض
                  </Button>
                </div>
              )}
            </Card>
          ))}
          <Card>
            <Pagination
              pageNumber={data.pageNumber}
              totalPages={data.totalPages}
              totalCount={data.totalCount}
              pageSize={data.pageSize}
              onPageChange={setPageNumber}
            />
          </Card>
        </div>
      )}
    </div>
  );
}
