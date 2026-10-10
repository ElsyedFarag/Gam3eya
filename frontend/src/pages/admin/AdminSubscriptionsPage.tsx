import { useEffect, useState } from 'react';
import toast from 'react-hot-toast';
import {
  Ban,
  CalendarClock,
  Coins,
  Layers,
  Pencil,
  Plus,
  Search,
  TrendingUp,
  Users2,
} from 'lucide-react';
import { Badge, Card, CardHeader } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Input, Select, Textarea } from '../../components/ui/Input';
import { Modal } from '../../components/ui/Modal';
import { Table, type Column } from '../../components/ui/Table';
import { Tabs } from '../../components/ui/Tabs';
import {
  CardSkeleton,
  ConfirmDialog,
  EmptyState,
  ErrorState,
  Pagination,
  Spinner,
} from '../../components/ui/Feedback';
import {
  useAdminCancelUserSubscription,
  useAdminPlans,
  useAdminSetUserSubscription,
  useAdminSubscriptions,
  useAdminSubscriptionStats,
  useCreatePlan,
  useUpdatePlan,
} from '../../hooks/useAdmin';
import { useAuthStore } from '../../store/authStore';
import { getErrorMessage } from '../../lib/api';
import { formatCurrency, formatDate, formatNumber, cx } from '../../lib/utils';
import type {
  AdminPlanListItem,
  AdminPlanPayload,
  AdminSubscriptionListItem,
  BillingCycle,
  Currency,
} from '../../lib/types';

const currencyOptions: Currency[] = ['EGP', 'USD', 'EUR', 'GBP'];

const subscriptionStatusLabels: Record<string, string> = {
  Active: 'نشط',
  Expired: 'منتهي',
  Canceled: 'ملغى',
};

const subscriptionStatusTone: Record<string, 'success' | 'neutral' | 'danger'> = {
  Active: 'success',
  Expired: 'neutral',
  Canceled: 'danger',
};

const billingCycleLabels: Record<string, string> = {
  Monthly: 'شهري',
  Yearly: 'سنوي',
};

function StatCard({
  label,
  value,
  icon: Icon,
  tone,
  hint,
}: {
  label: string;
  value: string;
  icon: React.ComponentType<{ className?: string }>;
  tone: 'nile' | 'gold' | 'success' | 'danger';
  hint?: string;
}) {
  const toneClasses = {
    nile: 'bg-nile-900 text-white',
    gold: 'bg-gold-600 text-white',
    success: 'bg-success-100 text-success-600 dark:bg-success-600/20 dark:text-success-100',
    danger: 'bg-danger-100 text-danger-600 dark:bg-danger-600/20 dark:text-danger-100',
  }[tone];

  return (
    <Card className="p-5">
      <div className="flex items-start justify-between gap-3">
        <div className="min-w-0">
          <p className="text-sm text-nile-700/60 dark:text-sand-200/60">{label}</p>
          <p className="mt-2 truncate font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50">{value}</p>
          {hint && <p className="mt-1 text-xs text-nile-700/50 dark:text-sand-200/50">{hint}</p>}
        </div>
        <div className={cx('flex size-11 shrink-0 items-center justify-center rounded-xl', toneClasses)}>
          <Icon className="size-5" />
        </div>
      </div>
    </Card>
  );
}

// ---------------------------------------------------------------------
// Plans tab
// ---------------------------------------------------------------------

const emptyPlanForm: AdminPlanPayload = {
  code: '',
  name: '',
  description: '',
  monthlyPrice: 0,
  yearlyPrice: 0,
  currency: 'EGP',
  maxActiveGroups: null,
  maxMembersPerGroup: null,
  allowOnlinePayments: true,
  allowExternalNotifications: true,
  isActive: true,
  sortOrder: 0,
};

function PlanFormModal({
  open,
  onClose,
  plan,
}: {
  open: boolean;
  onClose: () => void;
  /** null = creating a new plan, otherwise editing this one (Code becomes read-only). */
  plan: AdminPlanListItem | null;
}) {
  const [form, setForm] = useState<AdminPlanPayload>(emptyPlanForm);
  const createPlan = useCreatePlan();
  const updatePlan = useUpdatePlan();
  const saving = createPlan.isPending || updatePlan.isPending;

  useEffect(() => {
    if (!open) return;
    setForm(
      plan
        ? {
            code: plan.code,
            name: plan.name,
            description: plan.description ?? '',
            monthlyPrice: plan.monthlyPrice,
            yearlyPrice: plan.yearlyPrice,
            currency: (plan.currency as Currency) ?? 'EGP',
            maxActiveGroups: plan.maxActiveGroups ?? null,
            maxMembersPerGroup: plan.maxMembersPerGroup ?? null,
            allowOnlinePayments: plan.allowOnlinePayments,
            allowExternalNotifications: plan.allowExternalNotifications,
            isActive: plan.isActive,
            sortOrder: plan.sortOrder,
          }
        : emptyPlanForm,
    );
  }, [open, plan]);

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();

    const payload: AdminPlanPayload = {
      ...form,
      name: form.name.trim(),
      description: form.description?.trim() || null,
      code: form.code?.trim().toLowerCase(),
    };

    const onSuccess = () => {
      toast.success(plan ? 'تم تحديث الباقة بنجاح' : 'تم إنشاء الباقة بنجاح');
      onClose();
    };
    const onError = (err: unknown) => toast.error(getErrorMessage(err));

    if (plan) {
      updatePlan.mutate({ planId: plan.id, payload }, { onSuccess, onError });
    } else {
      createPlan.mutate(payload, { onSuccess, onError });
    }
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      title={plan ? `تعديل باقة "${plan.name}"` : 'إنشاء باقة جديدة'}
      subtitle={plan ? undefined : 'الباقات الجديدة لا تكون افتراضية أبدًا - الباقة المجانية الافتراضية ثابتة.'}
      size="lg"
      footer={
        <>
          <Button variant="outline" onClick={onClose} disabled={saving}>
            إلغاء
          </Button>
          <Button onClick={handleSubmit} loading={saving}>
            {plan ? 'حفظ التعديلات' : 'إنشاء الباقة'}
          </Button>
        </>
      }
    >
      <form className="space-y-4" onSubmit={handleSubmit}>
        <div className="grid gap-4 sm:grid-cols-2">
          <Input
            label="اسم الباقة"
            required
            value={form.name}
            onChange={(e) => setForm((f) => ({ ...f, name: e.target.value }))}
          />
          <Input
            label="الكود (معرّف ثابت)"
            required
            disabled={!!plan}
            hint={plan ? 'لا يمكن تغيير الكود بعد الإنشاء' : 'حروف إنجليزية صغيرة وأرقام وشرطات فقط، مثال: pro-plus'}
            value={form.code}
            onChange={(e) => setForm((f) => ({ ...f, code: e.target.value }))}
          />
        </div>

        <Textarea
          label="الوصف (اختياري)"
          value={form.description ?? ''}
          onChange={(e) => setForm((f) => ({ ...f, description: e.target.value }))}
        />

        <div className="grid gap-4 sm:grid-cols-3">
          <Input
            type="number"
            min={0}
            step="0.01"
            label="السعر الشهري"
            required
            value={form.monthlyPrice}
            onChange={(e) => setForm((f) => ({ ...f, monthlyPrice: Number(e.target.value) }))}
          />
          <Input
            type="number"
            min={0}
            step="0.01"
            label="السعر السنوي"
            required
            value={form.yearlyPrice}
            onChange={(e) => setForm((f) => ({ ...f, yearlyPrice: Number(e.target.value) }))}
          />
          <Select
            label="العملة"
            value={form.currency}
            onChange={(e) => setForm((f) => ({ ...f, currency: e.target.value as Currency }))}
          >
            {currencyOptions.map((c) => (
              <option key={c} value={c}>
                {c}
              </option>
            ))}
          </Select>
        </div>

        <div className="grid gap-4 sm:grid-cols-2">
          <Input
            type="number"
            min={1}
            label="أقصى عدد جمعيات نشطة"
            hint="اتركه فارغًا لعدد غير محدود"
            value={form.maxActiveGroups ?? ''}
            onChange={(e) =>
              setForm((f) => ({ ...f, maxActiveGroups: e.target.value === '' ? null : Number(e.target.value) }))
            }
          />
          <Input
            type="number"
            min={1}
            label="أقصى عدد أعضاء لكل جمعية"
            hint="اتركه فارغًا لعدد غير محدود"
            value={form.maxMembersPerGroup ?? ''}
            onChange={(e) =>
              setForm((f) => ({ ...f, maxMembersPerGroup: e.target.value === '' ? null : Number(e.target.value) }))
            }
          />
        </div>

        <div className="grid gap-3 sm:grid-cols-2">
          <label className="flex items-center gap-2.5 rounded-xl border border-nile-200 dark:border-nile-700 px-3.5 py-2.5 text-sm">
            <input
              type="checkbox"
              className="size-4 rounded border-nile-300 text-nile-800 dark:text-sand-100 focus:ring-nile-500"
              checked={form.allowOnlinePayments}
              onChange={(e) => setForm((f) => ({ ...f, allowOnlinePayments: e.target.checked }))}
            />
            الدفع الإلكتروني للأعضاء
          </label>
          <label className="flex items-center gap-2.5 rounded-xl border border-nile-200 dark:border-nile-700 px-3.5 py-2.5 text-sm">
            <input
              type="checkbox"
              className="size-4 rounded border-nile-300 text-nile-800 dark:text-sand-100 focus:ring-nile-500"
              checked={form.allowExternalNotifications}
              onChange={(e) => setForm((f) => ({ ...f, allowExternalNotifications: e.target.checked }))}
            />
            إشعارات SMS / واتساب
          </label>
        </div>

        <div className="grid gap-4 sm:grid-cols-2">
          <Input
            type="number"
            min={0}
            label="ترتيب العرض"
            hint="الأصغر يظهر أولًا في صفحة الأسعار"
            value={form.sortOrder}
            onChange={(e) => setForm((f) => ({ ...f, sortOrder: Number(e.target.value) }))}
          />
          <label className="flex items-center gap-2.5 self-end rounded-xl border border-nile-200 dark:border-nile-700 px-3.5 py-2.5 text-sm">
            <input
              type="checkbox"
              className="size-4 rounded border-nile-300 text-nile-800 dark:text-sand-100 focus:ring-nile-500"
              checked={form.isActive}
              disabled={!!plan?.isDefault}
              onChange={(e) => setForm((f) => ({ ...f, isActive: e.target.checked }))}
            />
            متاحة للاشتراك (ظاهرة في صفحة الأسعار)
          </label>
        </div>
      </form>
    </Modal>
  );
}

function PlansTab({ canManage }: { canManage: boolean }) {
  const { data: plans, isLoading, isError, error, refetch } = useAdminPlans();
  const [formOpen, setFormOpen] = useState(false);
  const [editingPlan, setEditingPlan] = useState<AdminPlanListItem | null>(null);

  function openCreate() {
    setEditingPlan(null);
    setFormOpen(true);
  }

  function openEdit(plan: AdminPlanListItem) {
    setEditingPlan(plan);
    setFormOpen(true);
  }

  const columns: Column<AdminPlanListItem>[] = [
    {
      header: 'الباقة',
      cell: (p) => (
        <div>
          <div className="flex items-center gap-2">
            <p className="font-medium text-nile-950 dark:text-sand-50">{p.name}</p>
            {p.isDefault && <Badge tone="info">افتراضية</Badge>}
            {!p.isActive && <Badge tone="neutral">معطّلة</Badge>}
          </div>
          <p className="text-xs text-nile-700/50 dark:text-sand-200/50">{p.code}</p>
        </div>
      ),
    },
    {
      header: 'السعر',
      cell: (p) =>
        p.isDefault ? (
          'مجانية'
        ) : (
          <div className="text-xs">
            <p>{formatCurrency(p.monthlyPrice, p.currency)} / شهريًا</p>
            <p className="text-nile-700/50 dark:text-sand-200/50">{formatCurrency(p.yearlyPrice, p.currency)} / سنويًا</p>
          </div>
        ),
    },
    {
      header: 'الحدود',
      cell: (p) => (
        <div className="text-xs text-nile-700/70 dark:text-sand-200/70">
          <p>{p.maxActiveGroups === null ? 'جمعيات غير محدودة' : `${p.maxActiveGroups} جمعية نشطة`}</p>
          <p>{p.maxMembersPerGroup === null ? 'أعضاء غير محدودين' : `${p.maxMembersPerGroup} عضو/جمعية`}</p>
        </div>
      ),
    },
    { header: 'المشتركون النشطون', cell: (p) => formatNumber(p.activeSubscribersCount) },
    ...(canManage
      ? ([
          {
            header: '',
            cell: (p: AdminPlanListItem) => (
              <Button size="sm" variant="outline" icon={<Pencil className="size-3.5" />} onClick={() => openEdit(p)}>
                تعديل
              </Button>
            ),
          },
        ] as Column<AdminPlanListItem>[])
      : []),
  ];

  return (
    <Card>
      <CardHeader
        title="الباقات"
        subtitle="كل الباقات المتاحة على المنصة، بما فيها المعطّلة"
        action={
          canManage && (
            <Button size="sm" icon={<Plus className="size-4" />} onClick={openCreate}>
              باقة جديدة
            </Button>
          )
        }
      />
      {isLoading ? (
        <Spinner />
      ) : isError ? (
        <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
      ) : !plans || plans.length === 0 ? (
        <EmptyState title="لا توجد باقات بعد" />
      ) : (
        <Table columns={columns} rows={plans} keyExtractor={(p) => p.id} />
      )}

      {canManage && <PlanFormModal open={formOpen} onClose={() => setFormOpen(false)} plan={editingPlan} />}
    </Card>
  );
}

// ---------------------------------------------------------------------
// Subscriptions tab
// ---------------------------------------------------------------------

function SetSubscriptionModal({
  open,
  onClose,
  subscription,
  plans,
}: {
  open: boolean;
  onClose: () => void;
  subscription: AdminSubscriptionListItem | null;
  plans: AdminPlanListItem[];
}) {
  const setSubscription = useAdminSetUserSubscription();
  const [planId, setPlanId] = useState('');
  const [billingCycle, setBillingCycle] = useState<BillingCycle>('Monthly');
  const [periodEnd, setPeriodEnd] = useState('');

  useEffect(() => {
    if (!open || !subscription) return;
    setPlanId(subscription.planId);
    setBillingCycle((subscription.billingCycle as BillingCycle) || 'Monthly');
    const in30Days = new Date();
    in30Days.setDate(in30Days.getDate() + 30);
    setPeriodEnd(in30Days.toISOString().slice(0, 10));
  }, [open, subscription]);

  if (!subscription) return null;

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!subscription || !planId || !periodEnd) return;

    setSubscription.mutate(
      {
        userId: subscription.userId,
        payload: {
          planId,
          billingCycle,
          // End-of-day so an admin picking "today" still passes the
          // backend's "must be in the future" check.
          currentPeriodEnd: new Date(`${periodEnd}T23:59:59`).toISOString(),
        },
      },
      {
        onSuccess: () => {
          toast.success('تم تحديث اشتراك المستخدم بنجاح');
          onClose();
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      title="تعديل اشتراك المستخدم"
      subtitle={`${subscription.userFullName} (${subscription.userEmail})`}
      size="sm"
      footer={
        <>
          <Button variant="outline" onClick={onClose} disabled={setSubscription.isPending}>
            إلغاء
          </Button>
          <Button onClick={handleSubmit} loading={setSubscription.isPending}>
            حفظ
          </Button>
        </>
      }
    >
      <form className="space-y-4" onSubmit={handleSubmit}>
        <Select label="الباقة" value={planId} onChange={(e) => setPlanId(e.target.value)}>
          {plans.map((p) => (
            <option key={p.id} value={p.id}>
              {p.name} {p.isDefault ? '(مجانية)' : ''}
            </option>
          ))}
        </Select>
        <Select
          label="دورة الفوترة"
          value={billingCycle}
          onChange={(e) => setBillingCycle(e.target.value as BillingCycle)}
        >
          <option value="Monthly">شهري</option>
          <option value="Yearly">سنوي</option>
        </Select>
        <Input
          type="date"
          label="تاريخ نهاية الفترة الحالية"
          required
          value={periodEnd}
          onChange={(e) => setPeriodEnd(e.target.value)}
        />
        <p className="text-xs text-nile-700/50 dark:text-sand-200/50">
          هيتفعّل الاشتراك فورًا بغض النظر عن حالته الحالية - ده بيعمل تجاوز مباشر من غير المرور بموفّر الدفع.
        </p>
      </form>
    </Modal>
  );
}

function SubscriptionsTab({ canManage }: { canManage: boolean }) {
  const [pageNumber, setPageNumber] = useState(1);
  const [search, setSearch] = useState('');
  const [status, setStatus] = useState('');
  const [planId, setPlanId] = useState('');
  const [editingSubscription, setEditingSubscription] = useState<AdminSubscriptionListItem | null>(null);
  const [cancelingSubscription, setCancelingSubscription] = useState<AdminSubscriptionListItem | null>(null);

  const { data: plans } = useAdminPlans();
  const { data, isLoading, isError, error, refetch } = useAdminSubscriptions({
    pageNumber,
    pageSize: 20,
    search: search || undefined,
    status: status || undefined,
    planId: planId || undefined,
  });
  const cancelSubscription = useAdminCancelUserSubscription();

  function handleCancel() {
    if (!cancelingSubscription) return;
    cancelSubscription.mutate(cancelingSubscription.userId, {
      onSuccess: () => {
        toast.success('تم إلغاء اشتراك المستخدم');
        setCancelingSubscription(null);
      },
      onError: (err) => {
        toast.error(getErrorMessage(err));
        setCancelingSubscription(null);
      },
    });
  }

  const columns: Column<AdminSubscriptionListItem>[] = [
    {
      header: 'المستخدم',
      cell: (s) => (
        <div>
          <p className="font-medium text-nile-950 dark:text-sand-50">{s.userFullName}</p>
          <p className="text-xs text-nile-700/50 dark:text-sand-200/50">{s.userEmail}</p>
        </div>
      ),
    },
    { header: 'الباقة', cell: (s) => s.planName },
    { header: 'الدورة', cell: (s) => billingCycleLabels[s.billingCycle] ?? s.billingCycle },
    {
      header: 'الحالة',
      cell: (s) => (
        <Badge tone={subscriptionStatusTone[s.status] ?? 'neutral'}>
          {subscriptionStatusLabels[s.status] ?? s.status}
        </Badge>
      ),
    },
    { header: 'نهاية الفترة', cell: (s) => formatDate(s.currentPeriodEnd) },
    ...(canManage
      ? ([
          {
            header: '',
            cell: (s: AdminSubscriptionListItem) => (
              <div className="flex justify-end gap-2">
                <Button size="sm" variant="outline" icon={<Pencil className="size-3.5" />} onClick={() => setEditingSubscription(s)}>
                  تعديل
                </Button>
                {s.status === 'Active' && s.planCode !== 'free' && (
                  <Button
                    size="sm"
                    variant="outline"
                    icon={<Ban className="size-3.5" />}
                    onClick={() => setCancelingSubscription(s)}
                  >
                    إلغاء
                  </Button>
                )}
              </div>
            ),
          },
        ] as Column<AdminSubscriptionListItem>[])
      : []),
  ];

  return (
    <Card>
      <CardHeader title="اشتراكات المستخدمين" subtitle="كل اشتراك على المنصة، مستخدم واحد لكل صف" />

      <div className="grid grid-cols-1 gap-3 border-b border-nile-100 dark:border-nile-800 p-4 sm:grid-cols-4">
        <Input
          className="sm:col-span-2"
          icon={<Search className="size-4" />}
          placeholder="بحث بالاسم أو البريد"
          value={search}
          onChange={(e) => {
            setSearch(e.target.value);
            setPageNumber(1);
          }}
        />
        <Select
          placeholder="كل الباقات"
          value={planId}
          onChange={(e) => {
            setPlanId(e.target.value);
            setPageNumber(1);
          }}
        >
          {plans?.map((p) => (
            <option key={p.id} value={p.id}>
              {p.name}
            </option>
          ))}
        </Select>
        <Select
          placeholder="كل الحالات"
          value={status}
          onChange={(e) => {
            setStatus(e.target.value);
            setPageNumber(1);
          }}
        >
          <option value="Active">نشط</option>
          <option value="Expired">منتهي</option>
          <option value="Canceled">ملغى</option>
        </Select>
      </div>

      {isLoading ? (
        <Spinner />
      ) : isError ? (
        <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
      ) : !data || data.items.length === 0 ? (
        <EmptyState title="مفيش اشتراكات مطابقة" />
      ) : (
        <>
          <Table columns={columns} rows={data.items} keyExtractor={(s) => s.id} />
          <Pagination
            pageNumber={data.pageNumber}
            totalPages={data.totalPages}
            totalCount={data.totalCount}
            pageSize={data.pageSize}
            onPageChange={setPageNumber}
          />
        </>
      )}

      {canManage && (
        <>
          <SetSubscriptionModal
            open={!!editingSubscription}
            onClose={() => setEditingSubscription(null)}
            subscription={editingSubscription}
            plans={plans ?? []}
          />
          <ConfirmDialog
            open={!!cancelingSubscription}
            onClose={() => setCancelingSubscription(null)}
            onConfirm={handleCancel}
            title="إلغاء اشتراك المستخدم"
            description={`متأكد إنك عايز تلغي اشتراك "${cancelingSubscription?.userFullName}"؟ هيفضل يقدر يستخدم باقته لحد ${formatDate(
              cancelingSubscription?.currentPeriodEnd,
            )} ثم يرجع تلقائيًا للباقة المجانية.`}
            confirmLabel="تأكيد الإلغاء"
            danger
            loading={cancelSubscription.isPending}
          />
        </>
      )}
    </Card>
  );
}

// ---------------------------------------------------------------------
// Page
// ---------------------------------------------------------------------

export default function AdminSubscriptionsPage() {
  const [tab, setTab] = useState('plans');
  const canManage = useAuthStore((s) => s.hasRole('SuperAdmin'));
  const { data: stats, isLoading: statsLoading } = useAdminSubscriptionStats();

  return (
    <div className="space-y-5">
      <div>
        <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">إدارة الاشتراكات</h2>
        <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">
          إدارة الباقات واشتراكات المستخدمين على مستوى المنصة بالكامل
          {!canManage && ' - العرض فقط، التعديل مقصور على المشرف العام'}
        </p>
      </div>

      {statsLoading ? (
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {Array.from({ length: 4 }).map((_, i) => (
            <CardSkeleton key={i} />
          ))}
        </div>
      ) : stats ? (
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <StatCard label="إجمالي الاشتراكات" value={formatNumber(stats.totalSubscriptions)} icon={Layers} tone="nile" />
          <StatCard
            label="اشتراكات مدفوعة نشطة"
            value={formatNumber(stats.paidActiveSubscriptions)}
            icon={Users2}
            tone="success"
          />
          <StatCard
            label="إيراد شهري تقديري"
            value={
              stats.estimatedMonthlyRevenue.length === 0
                ? formatCurrency(0)
                : stats.estimatedMonthlyRevenue.map((r) => formatCurrency(r.amount, r.currency)).join(' + ')
            }
            hint="تقدير معدّل شهريًا، مش المحصّل فعليًا"
            icon={TrendingUp}
            tone="gold"
          />
          <StatCard
            label="اشتراكات ملغاة"
            value={formatNumber(stats.canceledSubscriptions)}
            hint={`${formatNumber(stats.expiredSubscriptions)} منتهية أيضًا`}
            icon={CalendarClock}
            tone="danger"
          />
        </div>
      ) : null}

      {stats && stats.activeByPlan.length > 0 && (
        <Card className="p-5">
          <p className="mb-3 text-sm font-semibold text-nile-950 dark:text-sand-50">توزيع المشتركين النشطين حسب الباقة</p>
          <div className="flex flex-wrap gap-2">
            {stats.activeByPlan.map((p) => (
              <span
                key={p.planId}
                className="inline-flex items-center gap-1.5 rounded-full bg-sand-100 px-3 py-1.5 text-xs font-medium text-nile-800 dark:text-sand-100"
              >
                <Coins className="size-3.5 text-nile-600" />
                {p.planName}: {formatNumber(p.count)}
              </span>
            ))}
          </div>
        </Card>
      )}

      <Tabs
        items={[
          { key: 'plans', label: 'الباقات' },
          { key: 'subscriptions', label: 'اشتراكات المستخدمين' },
        ]}
        active={tab}
        onChange={setTab}
      />

      {tab === 'plans' ? <PlansTab canManage={canManage} /> : <SubscriptionsTab canManage={canManage} />}
    </div>
  );
}
