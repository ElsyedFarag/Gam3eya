import { useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import toast from 'react-hot-toast';
import {
  ArrowRight,
  Ban,
  CheckCircle2,
  ChevronDown,
  Coins,
  Pencil,
  Play,
  PauseCircle,
  Users2,
} from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Tabs } from '../../components/ui/Tabs';
import { ErrorState, Spinner, ConfirmDialog } from '../../components/ui/Feedback';
import {
  useActivateGroup,
  useCancelGroup,
  useCompleteGroup,
  useGroup,
  usePauseGroup,
  useResumeGroup,
  useUpdateGroup,
} from '../../hooks/useGroups';
import { useGroupPermissions } from '../../hooks/useGroupPermissions';
import { getErrorMessage } from '../../lib/api';
import { formatCurrency, formatDate, frequencyLabels, groupStatusLabels, groupStatusTone } from '../../lib/utils';
import { GroupFormModal } from './GroupFormModal';
import { OverviewTab } from './tabs/OverviewTab';
import { MembersTab } from './tabs/MembersTab';
import { CyclesTab } from './tabs/CyclesTab';
import { InstallmentsTab } from './tabs/InstallmentsTab';
import { PaymentsTab } from './tabs/PaymentsTab';
import { PayoutsTab } from './tabs/PayoutsTab';
import { ReportsTab } from './tabs/ReportsTab';

type LifecycleAction = 'activate' | 'pause' | 'resume' | 'complete' | 'cancel' | null;

export default function GroupDetailsPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [tab, setTab] = useState('overview');
  const [editOpen, setEditOpen] = useState(false);
  const [actionsOpen, setActionsOpen] = useState(false);
  const [confirmAction, setConfirmAction] = useState<LifecycleAction>(null);

  const { data: group, isLoading, isError, error, refetch } = useGroup(id);
  const { isManager, canRecordPayments } = useGroupPermissions(group);
  const updateGroup = useUpdateGroup(id ?? '');
  const activate = useActivateGroup();
  const pause = usePauseGroup();
  const resume = useResumeGroup();
  const complete = useCompleteGroup();
  const cancel = useCancelGroup();

  if (isLoading) return <Spinner label="جاري تحميل بيانات الجمعية..." />;
  if (isError) return <ErrorState message={getErrorMessage(error)} onRetry={refetch} />;
  if (!group || !id) return null;

  const actionMap = { activate, pause, resume, complete, cancel };
  const actionLabels: Record<Exclude<LifecycleAction, null>, string> = {
    activate: 'تفعيل الجمعية',
    pause: 'إيقاف الجمعية مؤقتًا',
    resume: 'استئناف الجمعية',
    complete: 'إنهاء الجمعية',
    cancel: 'إلغاء الجمعية',
  };

  function runAction() {
    if (!confirmAction) return;
    const mutation = actionMap[confirmAction];
    mutation.mutate(id!, {
      onSuccess: () => {
        toast.success('تم تنفيذ الإجراء بنجاح');
        setConfirmAction(null);
      },
      onError: (err) => {
        toast.error(getErrorMessage(err));
        setConfirmAction(null);
      },
    });
  }

  const lifecycleOptions: { key: Exclude<LifecycleAction, null>; label: string; icon: React.ReactNode; show: boolean }[] = [
    { key: 'activate', label: 'تفعيل', icon: <Play className="size-4" />, show: group.status === 'Draft' || group.status === 'Pending' },
    { key: 'pause', label: 'إيقاف مؤقت', icon: <PauseCircle className="size-4" />, show: group.status === 'Active' },
    { key: 'resume', label: 'استئناف', icon: <Play className="size-4" />, show: group.status === 'Paused' },
    { key: 'complete', label: 'إنهاء', icon: <CheckCircle2 className="size-4" />, show: group.status === 'Active' || group.status === 'Paused' },
    { key: 'cancel', label: 'إلغاء الجمعية', icon: <Ban className="size-4" />, show: !['Completed', 'Cancelled'].includes(group.status) },
  ];
  const visibleActions = lifecycleOptions.filter((o) => o.show);

  const tabItems = [
    { key: 'overview', label: 'نظرة عامة' },
    { key: 'members', label: 'الأعضاء', count: group.membersCount },
    { key: 'cycles', label: 'الدورات' },
    { key: 'installments', label: 'الأقساط' },
    { key: 'payments', label: 'الدفعات' },
    { key: 'payouts', label: 'المستحقات' },
    { key: 'reports', label: 'التقارير' },
  ];

  return (
    <div className="space-y-5">
      <button
        onClick={() => navigate('/groups')}
        className="inline-flex items-center gap-1.5 text-sm font-medium text-nile-700/60 dark:text-sand-200/60 hover:text-nile-900 dark:hover:text-sand-50"
      >
        <ArrowRight className="size-4" />
        الرجوع لكل الجمعيات
      </button>

      <Card className="p-4 sm:p-5">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div className="flex items-start gap-3 sm:gap-4">
            <div className="flex size-11 shrink-0 items-center justify-center rounded-2xl bg-nile-900 text-gold-400 sm:size-14">
              <Coins className="size-5 sm:size-6" />
            </div>
            <div className="min-w-0">
              <div className="flex flex-wrap items-center gap-2">
                <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">{group.name}</h2>
                <Badge tone={groupStatusTone(group.status)}>{groupStatusLabels[group.status]}</Badge>
              </div>
              {group.description && <p className="mt-1 max-w-lg text-sm text-nile-700/60 dark:text-sand-200/60">{group.description}</p>}
              <div className="mt-3 flex flex-wrap gap-x-5 gap-y-1.5 text-sm text-nile-700/70 dark:text-sand-200/70">
                <span>{formatCurrency(group.contributionAmount, group.currency)} / {frequencyLabels[group.frequency]}</span>
                <span className="inline-flex items-center gap-1">
                  <Users2 className="size-3.5" /> {group.membersCount} عضو
                </span>
                <span>يبدأ {formatDate(group.startDate)}</span>
              </div>
            </div>
          </div>

          <div className="flex items-center gap-2">
            {isManager && (
              <Button variant="outline" size="sm" icon={<Pencil className="size-4" />} onClick={() => setEditOpen(true)}>
                تعديل
              </Button>
            )}
            {isManager && visibleActions.length > 0 && (
              <div className="relative">
                <Button size="sm" onClick={() => setActionsOpen((v) => !v)}>
                  إجراءات
                  <ChevronDown className="size-4" />
                </Button>
                {actionsOpen && (
                  <>
                    <div className="fixed inset-0 z-10" onClick={() => setActionsOpen(false)} />
                    <div className="fixed inset-x-3 top-16 z-20 rounded-2xl border border-nile-100 dark:border-nile-800 bg-white dark:bg-nile-900 p-1.5 shadow-xl shadow-nile-950/10 sm:absolute sm:inset-x-auto sm:top-auto sm:left-0 sm:mt-2 sm:w-48">
                      {visibleActions.map((opt) => (
                        <button
                          key={opt.key}
                          onClick={() => {
                            setActionsOpen(false);
                            setConfirmAction(opt.key);
                          }}
                          className="flex w-full items-center gap-2 rounded-xl px-3 py-2 text-sm font-medium text-nile-800 dark:text-sand-100 hover:bg-sand-100 dark:hover:bg-nile-800"
                        >
                          {opt.icon}
                          {opt.label}
                        </button>
                      ))}
                    </div>
                  </>
                )}
              </div>
            )}
          </div>
        </div>
      </Card>

      <Card className="overflow-hidden">
        <Tabs items={tabItems} active={tab} onChange={setTab} />
        <div className="p-5">
          {tab === 'overview' && <OverviewTab group={group} />}
          {tab === 'members' && <MembersTab groupId={id} groupStatus={group.status} isManager={isManager} />}
          {tab === 'cycles' && <CyclesTab groupId={id} />}
          {tab === 'installments' && <InstallmentsTab groupId={id} />}
          {tab === 'payments' && (
            <PaymentsTab
              groupId={id}
              currency={group.currency}
              canRecordPayments={canRecordPayments}
              canReversePayments={isManager}
            />
          )}
          {tab === 'payouts' && <PayoutsTab groupId={id} currency={group.currency} isManager={isManager} />}
          {tab === 'reports' && <ReportsTab groupId={id} currency={group.currency} />}
        </div>
      </Card>

      <GroupFormModal
        open={editOpen}
        onClose={() => setEditOpen(false)}
        initial={group}
        loading={updateGroup.isPending}
        onSubmit={(payload) =>
          updateGroup.mutate(payload, {
            onSuccess: () => {
              toast.success('تم حفظ التعديلات');
              setEditOpen(false);
            },
            onError: (err) => toast.error(getErrorMessage(err)),
          })
        }
      />

      <ConfirmDialog
        open={!!confirmAction}
        onClose={() => setConfirmAction(null)}
        onConfirm={runAction}
        title={confirmAction ? actionLabels[confirmAction] : ''}
        description="هل إنت متأكد من تنفيذ هذا الإجراء؟"
        danger={confirmAction === 'cancel'}
        loading={confirmAction ? actionMap[confirmAction].isPending : false}
      />
    </div>
  );
}
