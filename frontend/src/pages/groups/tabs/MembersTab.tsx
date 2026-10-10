import { useState } from 'react';
import toast from 'react-hot-toast';
import { ChevronDown, Dices, Loader2, Mail, MoreVertical, Plus, Search, Shield, UserCheck, UserMinus, UserX } from 'lucide-react';
import { Badge } from '../../../components/ui/Card';
import { TrustBadge } from '../../../components/ui/TrustBadge';
import { Button } from '../../../components/ui/Button';
import { Input, Select } from '../../../components/ui/Input';
import { Table, type Column } from '../../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, TableSkeleton, ConfirmDialog } from '../../../components/ui/Feedback';
import {
  useActivateMember,
  useAddMember,
  useGroupMembers,
  useRunGroupDraw,
  useSuspendMember,
  useUpdateMember,
  useWithdrawMember,
} from '../../../hooks/useMembers';
import { useCreateInvitation } from '../../../hooks/useGroups';
import { useDebouncedValue } from '../../../hooks/useDebouncedValue';
import { useAuthStore } from '../../../store/authStore';
import { getErrorMessage } from '../../../lib/api';
import { cx, formatCurrency, fullName, initials, memberRoleLabels, memberStatusLabels, memberStatusTone } from '../../../lib/utils';
import type { GroupDrawResponse, GroupMemberResponse, GroupMemberStatus, GroupStatus } from '../../../lib/types';
import { MemberFormModal } from '../MemberFormModal';
import { InviteMemberModal } from '../InviteMemberModal';
import { GuarantorsModal } from '../GuarantorsModal';
import { DrawResultModal } from '../DrawResultModal';

export function MembersTab({
  groupId,
  groupStatus,
  isManager,
}: {
  groupId: string;
  groupStatus: GroupStatus;
  /** Owner/Manager (أو أدمن عام) - بيتحكم في ظهور أزرار الإدارة وأعمدة حساسة زي التقييم. */
  isManager: boolean;
}) {
  const currentUserId = useAuthStore((s) => s.user?.userId);
  const [pageNumber, setPageNumber] = useState(1);
  const [search, setSearch] = useState('');
  const [status, setStatus] = useState<GroupMemberStatus | ''>('');
  const [addOpen, setAddOpen] = useState(false);
  const [inviteOpen, setInviteOpen] = useState(false);
  const [editMember, setEditMember] = useState<GroupMemberResponse | null>(null);
  const [guarantorsTarget, setGuarantorsTarget] = useState<GroupMemberResponse | null>(null);
  const [menuOpenId, setMenuOpenId] = useState<string | null>(null);
  const [confirmTarget, setConfirmTarget] = useState<{ member: GroupMemberResponse; action: 'suspend' | 'activate' | 'withdraw' } | null>(null);
  const [confirmDrawOpen, setConfirmDrawOpen] = useState(false);
  const [drawResult, setDrawResult] = useState<GroupDrawResponse | null>(null);

  const debouncedSearch = useDebouncedValue(search);

  const { data, isLoading, isFetching, isError, error, refetch } = useGroupMembers(groupId, {
    pageNumber,
    pageSize: 10,
    search: debouncedSearch || undefined,
    status: status || undefined,
  });

  const addMember = useAddMember(groupId);
  const updateMember = useUpdateMember(groupId, editMember?.id ?? '');
  const suspendMember = useSuspendMember(groupId);
  const activateMember = useActivateMember(groupId);
  const withdrawMember = useWithdrawMember(groupId);
  const createInvitation = useCreateInvitation(groupId);
  const runDraw = useRunGroupDraw(groupId);

  // القرعة بتحدد ترتيب استلام الأعضاء عشوائيًا، ومسموحة قبل توليد دورات
  // الجمعية بس (يعني قبل ما تتفعّل عمليًا) عشان الترتيب ده بيتجمّد جوه
  // الدورات أول ما تتولّد.
  const canRunDraw = isManager && (groupStatus === 'Draft' || groupStatus === 'Pending');

  function handleRunDraw() {
    setConfirmDrawOpen(false);
    runDraw.mutate(undefined, {
      onSuccess: (result) => {
        toast.success('تمت القرعة بنجاح');
        if (result) setDrawResult(result);
      },
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  }

  const actionMutations = { suspend: suspendMember, activate: activateMember, withdraw: withdrawMember };
  const actionLabels = { suspend: 'إيقاف العضو', activate: 'تفعيل العضو', withdraw: 'سحب العضو من الجمعية' };

  function runConfirmedAction() {
    if (!confirmTarget) return;
    actionMutations[confirmTarget.action].mutate(confirmTarget.member.id, {
      onSuccess: () => {
        toast.success('تم تنفيذ الإجراء');
        setConfirmTarget(null);
      },
      onError: (err) => {
        toast.error(getErrorMessage(err));
        setConfirmTarget(null);
      },
    });
  }

  const columns: Column<GroupMemberResponse>[] = [
    {
      header: 'العضو',
      cell: (m) => (
        <div className="flex items-center gap-2.5">
          <span className="flex size-8 shrink-0 items-center justify-center rounded-full bg-nile-100 dark:bg-nile-800 text-xs font-bold text-nile-800 dark:text-sand-100">
            {initials(m.firstName, m.lastName)}
          </span>
          <div>
            <p className="font-semibold text-nile-950 dark:text-sand-50">{fullName(m.firstName, m.lastName)}</p>
            {m.email && <p className="text-xs text-nile-700/50 dark:text-sand-200/50">{m.email}</p>}
          </div>
        </div>
      ),
    },
    { header: 'الدور', cell: (m) => memberRoleLabels[m.role] },
    {
      header: 'التقييم',
      cell: (m) => <TrustBadge userId={m.userId} canView={isManager || m.userId === currentUserId} />,
    },
    { header: 'ترتيب القبض', cell: (m) => `#${m.collectionOrder}` },
    { header: 'قيمة القسط', cell: (m) => formatCurrency(m.contributionAmount) },
    { header: 'الحالة', cell: (m) => <Badge tone={memberStatusTone(m.status)}>{memberStatusLabels[m.status]}</Badge> },
    {
      header: '',
      headerClassName: 'w-10',
      cell: (m) => {
        const canRequestGuarantor = isManager || m.userId === currentUserId;
        if (!canRequestGuarantor) return null; // لا صلاحيات إدارة ولا حتى طلب ضامن لنفسه
        return (
          <div className="relative">
            <button
              onClick={(e) => {
                e.stopPropagation();
                setMenuOpenId(menuOpenId === m.id ? null : m.id);
              }}
              className="rounded-lg p-1.5 text-nile-700/50 dark:text-sand-200/50 hover:bg-sand-100 dark:hover:bg-nile-800"
            >
              <MoreVertical className="size-4" />
            </button>
            {menuOpenId === m.id && (
              <>
                <div className="fixed inset-0 z-10" onClick={() => setMenuOpenId(null)} />
                <div className="fixed inset-x-3 top-1/4 z-20 max-h-[70vh] overflow-y-auto rounded-xl border border-nile-100 dark:border-nile-800 bg-white dark:bg-nile-900 p-1.5 shadow-xl shadow-nile-950/10 sm:absolute sm:inset-x-auto sm:top-auto sm:left-0 sm:mt-1 sm:w-44">
                  {isManager && (
                    <button
                      onClick={() => {
                        setMenuOpenId(null);
                        setEditMember(m);
                      }}
                      className="flex w-full items-center gap-2 rounded-lg px-3 py-2 text-sm text-nile-800 dark:text-sand-100 hover:bg-sand-100 dark:hover:bg-nile-800"
                    >
                      <ChevronDown className="size-4 -rotate-90" />
                      تعديل بيانات
                    </button>
                  )}
                  {canRequestGuarantor && (
                    <button
                      onClick={() => {
                        setMenuOpenId(null);
                        setGuarantorsTarget(m);
                      }}
                      className="flex w-full items-center gap-2 rounded-lg px-3 py-2 text-sm text-nile-800 dark:text-sand-100 hover:bg-sand-100 dark:hover:bg-nile-800"
                    >
                      <Shield className="size-4" />
                      الضامنين
                    </button>
                  )}
                  {isManager && m.status === 'Active' && (
                    <button
                      onClick={() => {
                        setMenuOpenId(null);
                        setConfirmTarget({ member: m, action: 'suspend' });
                      }}
                      className="flex w-full items-center gap-2 rounded-lg px-3 py-2 text-sm text-warning-600 hover:bg-warning-100 dark:hover:bg-warning-600/20"
                    >
                      <UserX className="size-4" />
                      إيقاف
                    </button>
                  )}
                  {isManager && m.status === 'Suspended' && (
                    <button
                      onClick={() => {
                        setMenuOpenId(null);
                        setConfirmTarget({ member: m, action: 'activate' });
                      }}
                      className="flex w-full items-center gap-2 rounded-lg px-3 py-2 text-sm text-success-600 hover:bg-success-100 dark:hover:bg-success-600/20"
                    >
                      <UserCheck className="size-4" />
                      تفعيل
                    </button>
                  )}
                  {isManager && m.status === 'Active' && (
                    <button
                      onClick={() => {
                        setMenuOpenId(null);
                        setConfirmTarget({ member: m, action: 'withdraw' });
                      }}
                      className="flex w-full items-center gap-2 rounded-lg px-3 py-2 text-sm text-danger-600 hover:bg-danger-100 dark:hover:bg-danger-600/20"
                    >
                      <UserMinus className="size-4" />
                      سحب من الجمعية
                    </button>
                  )}
                </div>
              </>
            )}
          </div>
        );
      },
    },
  ];

  return (
    <div className="space-y-4">
      <div className="flex flex-col gap-3 sm:flex-row sm:flex-wrap sm:items-center sm:justify-between">
        <div className="flex flex-col gap-2 sm:flex-1 sm:flex-row sm:flex-wrap">
          <Input
            placeholder="ابحث بالاسم..."
            icon={search !== debouncedSearch ? <Loader2 className="animate-spin" /> : <Search />}
            className="w-full sm:max-w-xs"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPageNumber(1);
            }}
          />
          <Select
            placeholder="كل الحالات"
            className="w-full sm:max-w-[160px]"
            value={status}
            onChange={(e) => {
              setStatus(e.target.value as GroupMemberStatus | '');
              setPageNumber(1);
            }}
          >
            {Object.entries(memberStatusLabels).map(([k, v]) => (
              <option key={k} value={k}>
                {v}
              </option>
            ))}
          </Select>
        </div>
        <div className="flex flex-wrap gap-2">
          {canRunDraw && (
            <Button
              variant="outline"
              size="sm"
              icon={<Dices className="size-4" />}
              loading={runDraw.isPending}
              onClick={() => setConfirmDrawOpen(true)}
            >
              إجراء القرعة
            </Button>
          )}
          {isManager && (
            <Button variant="outline" size="sm" icon={<Mail className="size-4" />} onClick={() => setInviteOpen(true)}>
              دعوة عضو
            </Button>
          )}
          {isManager && (
            <Button size="sm" icon={<Plus className="size-4" />} onClick={() => setAddOpen(true)}>
              إضافة عضو
            </Button>
          )}
        </div>
      </div>

      {isLoading ? (
        <div className="rounded-none border-y border-nile-100 dark:border-nile-800 sm:rounded-xl sm:border">
          <TableSkeleton columns={6} />
        </div>
      ) : isError ? (
        <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
      ) : !data || data.items.length === 0 ? (
        <EmptyState title="مفيش أعضاء لسه" description="ابدأ بإضافة أول عضو في الجمعية." />
      ) : (
        <div
          className={cx(
            '-mx-5 rounded-none border-y border-nile-100 dark:border-nile-800 transition-opacity sm:mx-0 sm:rounded-xl sm:border',
            isFetching && 'opacity-60',
          )}
        >
          <Table columns={columns} rows={data.items} keyExtractor={(m) => m.id} />
          <Pagination
            pageNumber={data.pageNumber}
            totalPages={data.totalPages}
            totalCount={data.totalCount}
            pageSize={data.pageSize}
            onPageChange={setPageNumber}
          />
        </div>
      )}

      <MemberFormModal
        open={addOpen}
        mode="add"
        onClose={() => setAddOpen(false)}
        loading={addMember.isPending}
        onSubmitAdd={(payload) =>
          addMember.mutate(payload, {
            onSuccess: () => {
              toast.success('تم إضافة العضو بنجاح');
              setAddOpen(false);
            },
            onError: (err) => toast.error(getErrorMessage(err)),
          })
        }
      />

      <MemberFormModal
        open={!!editMember}
        mode="edit"
        member={editMember ?? undefined}
        onClose={() => setEditMember(null)}
        loading={updateMember.isPending}
        onSubmitEdit={(payload) =>
          updateMember.mutate(payload, {
            onSuccess: () => {
              toast.success('تم حفظ التعديلات');
              setEditMember(null);
            },
            onError: (err) => toast.error(getErrorMessage(err)),
          })
        }
      />

      <InviteMemberModal
        open={inviteOpen}
        onClose={() => setInviteOpen(false)}
        loading={createInvitation.isPending}
        onSubmit={(userId) =>
          createInvitation.mutate(userId, {
            onSuccess: () => {
              toast.success('تم إرسال الدعوة بنجاح');
              setInviteOpen(false);
            },
            onError: (err) => toast.error(getErrorMessage(err)),
          })
        }
      />

      {guarantorsTarget && (
        <GuarantorsModal
          open={!!guarantorsTarget}
          onClose={() => setGuarantorsTarget(null)}
          groupId={groupId}
          memberId={guarantorsTarget.id}
          memberName={fullName(guarantorsTarget.firstName, guarantorsTarget.lastName)}
        />
      )}

      <ConfirmDialog
        open={!!confirmTarget}
        onClose={() => setConfirmTarget(null)}
        onConfirm={runConfirmedAction}
        title={confirmTarget ? actionLabels[confirmTarget.action] : ''}
        description={confirmTarget ? `${actionLabels[confirmTarget.action]} لـ ${fullName(confirmTarget.member.firstName, confirmTarget.member.lastName)}؟` : ''}
        danger={confirmTarget?.action === 'withdraw'}
        loading={confirmTarget ? actionMutations[confirmTarget.action].isPending : false}
      />

      {groupStatus === 'Cancelled' && (
        <p className="text-xs text-nile-700/40 dark:text-sand-200/40">ملحوظة: الجمعية دي ملغاة، مفيش تعديلات هتتحفظ عليها.</p>
      )}

      <ConfirmDialog
        open={confirmDrawOpen}
        onClose={() => setConfirmDrawOpen(false)}
        onConfirm={handleRunDraw}
        title="إجراء القرعة"
        description="هيتم تحديد ترتيب استلام كل الأعضاء النشطين عشوائيًا، وهيلغي أي ترتيب سابق. متأكد؟"
        loading={runDraw.isPending}
      />

      <DrawResultModal open={!!drawResult} onClose={() => setDrawResult(null)} result={drawResult} />
    </div>
  );
}
