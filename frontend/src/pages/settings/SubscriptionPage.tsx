import { useState } from 'react';
import toast from 'react-hot-toast';
import { CheckCircle2, Crown, Sparkles, Zap } from 'lucide-react';
import { Card, CardHeader, Badge } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Spinner, ErrorState, ConfirmDialog } from '../../components/ui/Feedback';
import {
  useCancelSubscription,
  useInitiateSubscriptionCheckout,
  useMySubscription,
  usePlans,
} from '../../hooks/useSubscription';
import { useIdempotencyKey } from '../../hooks/usePayments';
import { getErrorMessage } from '../../lib/api';
import { formatCurrency, formatDate, cx } from '../../lib/utils';
import type { BillingCycle, PlanResponse } from '../../lib/types';

const planIcons = [Sparkles, Zap, Crown];

function LimitRow({ label, used, max }: { label: string; used: number; max: number | null }) {
  const unlimited = max === null;
  const pct = unlimited ? 0 : Math.min(100, (used / Math.max(max, 1)) * 100);
  const nearLimit = !unlimited && used >= max;

  return (
    <div>
      <div className="flex items-center justify-between text-xs">
        <span className="text-nile-700/70 dark:text-sand-200/70">{label}</span>
        <span className={cx('font-semibold', nearLimit ? 'text-danger-600' : 'text-nile-900 dark:text-sand-100')}>
          {used} {unlimited ? '' : `/ ${max}`} {unlimited && 'بلا حدود'}
        </span>
      </div>
      {!unlimited && (
        <div className="mt-1.5 h-1.5 w-full overflow-hidden rounded-full bg-nile-100 dark:bg-nile-800">
          <div
            className={cx('h-full rounded-full', nearLimit ? 'bg-danger-500' : 'bg-nile-700')}
            style={{ width: `${pct}%` }}
          />
        </div>
      )}
    </div>
  );
}

function PlanCard({
  plan,
  isCurrent,
  billingCycle,
  onSubscribe,
  loading,
  index,
}: {
  plan: PlanResponse;
  isCurrent: boolean;
  billingCycle: BillingCycle;
  onSubscribe: (plan: PlanResponse) => void;
  loading: boolean;
  index: number;
}) {
  const Icon = planIcons[index % planIcons.length];
  const price = billingCycle === 'Monthly' ? plan.monthlyPrice : plan.yearlyPrice;

  return (
    <Card className={cx('flex flex-col p-5', isCurrent && 'ring-2 ring-nile-800')}>
      <div className="flex items-center gap-2.5">
        <div className="flex size-9 items-center justify-center rounded-lg bg-nile-50 dark:bg-nile-800 text-nile-800 dark:text-sand-100">
          <Icon className="size-[18px]" />
        </div>
        <h3 className="font-display text-base font-bold text-nile-950 dark:text-sand-50">{plan.name}</h3>
        {isCurrent && <Badge tone="success">باقتك الحالية</Badge>}
      </div>

      {plan.description && <p className="mt-2 text-sm text-nile-700/70 dark:text-sand-200/70">{plan.description}</p>}

      <p className="mt-4">
        <span className="font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50">
          {plan.isDefault ? 'مجانية' : formatCurrency(price, plan.currency)}
        </span>
        {!plan.isDefault && (
          <span className="text-sm text-nile-700/60 dark:text-sand-200/60"> / {billingCycle === 'Monthly' ? 'شهريًا' : 'سنويًا'}</span>
        )}
      </p>

      <ul className="mt-4 space-y-2 text-sm text-nile-800 dark:text-sand-100">
        <li className="flex items-center gap-2">
          <CheckCircle2 className="size-4 shrink-0 text-success-600" />
          {plan.maxActiveGroups === null ? 'عدد جمعيات غير محدود' : `حتى ${plan.maxActiveGroups} جمعية نشطة`}
        </li>
        <li className="flex items-center gap-2">
          <CheckCircle2 className="size-4 shrink-0 text-success-600" />
          {plan.maxMembersPerGroup === null ? 'عدد أعضاء غير محدود' : `حتى ${plan.maxMembersPerGroup} عضو لكل جمعية`}
        </li>
        {plan.allowOnlinePayments && (
          <li className="flex items-center gap-2">
            <CheckCircle2 className="size-4 shrink-0 text-success-600" />
            الدفع الإلكتروني للأعضاء
          </li>
        )}
        {plan.allowExternalNotifications && (
          <li className="flex items-center gap-2">
            <CheckCircle2 className="size-4 shrink-0 text-success-600" />
            إشعارات SMS / واتساب
          </li>
        )}
      </ul>

      <div className="mt-5">
        {plan.isDefault ? (
          <Button variant="outline" size="sm" className="w-full" disabled>
            الباقة المجانية
          </Button>
        ) : isCurrent ? (
          <Button variant="outline" size="sm" className="w-full" disabled>
            مفعّلة حاليًا
          </Button>
        ) : (
          <Button size="sm" className="w-full" loading={loading} onClick={() => onSubscribe(plan)}>
            اشترك الآن
          </Button>
        )}
      </div>
    </Card>
  );
}

export default function SubscriptionPage() {
  const [billingCycle, setBillingCycle] = useState<BillingCycle>('Monthly');
  const [cancelOpen, setCancelOpen] = useState(false);
  const [checkoutPlanCode, setCheckoutPlanCode] = useState<string | null>(null);

  const { data: subscription, isLoading: subscriptionLoading, isError: subscriptionError } = useMySubscription();
  const { data: plans, isLoading: plansLoading, isError: plansError } = usePlans();

  const checkoutIdempotencyKey = useIdempotencyKey(checkoutPlanCode);
  const cancelIdempotencyKey = useIdempotencyKey(cancelOpen);

  const initiateCheckout = useInitiateSubscriptionCheckout();
  const cancelSubscription = useCancelSubscription();

  function handleSubscribe(plan: PlanResponse) {
    setCheckoutPlanCode(plan.code);
    initiateCheckout.mutate(
      { payload: { planCode: plan.code, billingCycle }, idempotencyKey: checkoutIdempotencyKey },
      {
        onSuccess: (result) => {
          // Full-page redirect to Paymob's hosted checkout - same
          // reasoning as the group-contribution flow, this is leaving
          // the SPA entirely for a third-party page.
          window.location.href = result.checkoutUrl;
        },
        onError: (err) => {
          toast.error(getErrorMessage(err));
          setCheckoutPlanCode(null);
        },
      },
    );
  }

  function handleCancel() {
    cancelSubscription.mutate(cancelIdempotencyKey, {
      onSuccess: () => {
        toast.success('تم إلغاء تجديد الاشتراك.');
        setCancelOpen(false);
      },
      onError: (err) => {
        toast.error(getErrorMessage(err));
        setCancelOpen(false);
      },
    });
  }

  if (subscriptionLoading || plansLoading) {
    return (
      <Card>
        <Spinner label="جاري تحميل بيانات الاشتراك..." />
      </Card>
    );
  }

  if (subscriptionError || plansError || !subscription || !plans) {
    return (
      <Card>
        <ErrorState message="تعذّر تحميل بيانات الاشتراك الآن. حاول مرة أخرى بعد قليل." />
      </Card>
    );
  }

  const canCancel = !subscription.plan.isDefault && subscription.status === 'Active';

  return (
    <div className="space-y-6">
      <Card>
        <CardHeader
          title="اشتراكك الحالي"
          subtitle={`باقة ${subscription.plan.name}${
            subscription.plan.isDefault
              ? ''
              : subscription.status === 'Canceled'
                ? ` - متاحة لحد ${formatDate(subscription.currentPeriodEnd)} ثم ترجع تلقائيًا للباقة المجانية`
                : ` - يتجدد بتاريخ ${formatDate(subscription.currentPeriodEnd)}`
          }`}
          action={
            canCancel && (
              <Button variant="outline" size="sm" onClick={() => setCancelOpen(true)}>
                إلغاء التجديد
              </Button>
            )
          }
        />

        <div className="grid gap-4 p-5 sm:grid-cols-2">
          <LimitRow
            label="الجمعيات النشطة"
            used={subscription.activeGroupsCount}
            max={subscription.plan.maxActiveGroups ?? null}
          />
        </div>
      </Card>

      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="font-display text-lg font-bold text-nile-950 dark:text-sand-50">الباقات المتاحة</h2>
        <div className="inline-flex rounded-xl border border-nile-200 dark:border-nile-700 bg-white dark:bg-nile-900 p-1">
          {(['Monthly', 'Yearly'] as const).map((cycle) => (
            <button
              key={cycle}
              onClick={() => setBillingCycle(cycle)}
              className={cx(
                'rounded-lg px-3.5 py-1.5 text-sm font-medium transition-colors',
                billingCycle === cycle ? 'bg-nile-900 text-white' : 'text-nile-700 dark:text-sand-200 hover:bg-nile-50 dark:hover:bg-nile-800',
              )}
            >
              {cycle === 'Monthly' ? 'شهري' : 'سنوي (وفّر أكتر)'}
            </button>
          ))}
        </div>
      </div>

      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {plans.map((plan, index) => (
          <PlanCard
            key={plan.id}
            plan={plan}
            index={index}
            billingCycle={billingCycle}
            isCurrent={plan.id === subscription.plan.id}
            loading={initiateCheckout.isPending && checkoutPlanCode === plan.code}
            onSubscribe={handleSubscribe}
          />
        ))}
      </div>

      <ConfirmDialog
        open={cancelOpen}
        onClose={() => setCancelOpen(false)}
        onConfirm={handleCancel}
        title="إلغاء تجديد الاشتراك"
        description={`هتفضل تقدر تستخدم باقة "${subscription.plan.name}" لحد ${formatDate(
          subscription.currentPeriodEnd,
        )}. بعدها هيرجع حسابك تلقائيًا للباقة المجانية.`}
        confirmLabel="تأكيد الإلغاء"
        danger
        loading={cancelSubscription.isPending}
      />
    </div>
  );
}
