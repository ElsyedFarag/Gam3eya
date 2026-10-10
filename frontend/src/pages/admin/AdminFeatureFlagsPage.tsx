import { useState } from 'react';
import toast from 'react-hot-toast';
import { OctagonAlert, Plus, Save, ToggleRight } from 'lucide-react';
import { Badge, Card, CardHeader } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Input } from '../../components/ui/Input';
import { EmptyState, ErrorState, Spinner } from '../../components/ui/Feedback';
import { useAdminFeatureFlags, useSaveFeatureFlag } from '../../hooks/useFeatureFlags';
import { getErrorMessage } from '../../lib/api';
import { useAuthStore } from '../../store/authStore';
import type { FeatureFlagItem } from '../../lib/types';

const KEY_PATTERN = /^[a-z0-9]+(-[a-z0-9]+)*$/;

/** Must match EmergencyControls.cs on the server. */
const EMERGENCY = [
  { key: 'pause-withdrawals', title: 'إيقاف السحب', hint: 'يمنع طلبات السحب الجديدة والموافقة على المعلّق. الرفض والاسترداد يفضلوا شغالين.' },
  { key: 'pause-topups', title: 'إيقاف الشحن', hint: 'يمنع بدء أي شحن جديد للمحفظة. الدفعات الجارية بتتسجل عادي.' },
  { key: 'pause-wallet-payments', title: 'إيقاف الدفع من المحفظة', hint: 'يمنع دفع الأقساط من رصيد المحفظة.' },
] as const;
const EMERGENCY_KEYS: readonly string[] = EMERGENCY.map((e) => e.key);

const isPaused = (f?: FeatureFlagItem) => !!f && f.isEnabled && !f.adminsOnly && f.rolloutPercentage >= 100;

function describeAudience(f: Pick<FeatureFlagItem, 'isEnabled' | 'rolloutPercentage' | 'adminsOnly'>) {
  if (!f.isEnabled) return { text: 'مغلقة للجميع', tone: 'neutral' as const };
  if (f.adminsOnly) return { text: 'للأدمن فقط', tone: 'info' as const };
  if (f.rolloutPercentage >= 100) return { text: 'مفتوحة للجميع', tone: 'success' as const };
  if (f.rolloutPercentage <= 0) return { text: 'مفعّلة لكن 0%', tone: 'warning' as const };
  return { text: `${f.rolloutPercentage}% من المستخدمين`, tone: 'warning' as const };
}

function FlagRow({ flag, canEdit }: { flag: FeatureFlagItem; canEdit: boolean }) {
  const save = useSaveFeatureFlag();
  const [description, setDescription] = useState(flag.description ?? '');
  const [isEnabled, setIsEnabled] = useState(flag.isEnabled);
  const [percentage, setPercentage] = useState(flag.rolloutPercentage);
  const [adminsOnly, setAdminsOnly] = useState(flag.adminsOnly);

  const dirty =
    description !== (flag.description ?? '') ||
    isEnabled !== flag.isEnabled ||
    percentage !== flag.rolloutPercentage ||
    adminsOnly !== flag.adminsOnly;

  const audience = describeAudience({ isEnabled, rolloutPercentage: percentage, adminsOnly });

  function handleSave() {
    save.mutate(
      {
        key: flag.key,
        payload: {
          description: description.trim() || null,
          isEnabled,
          rolloutPercentage: percentage,
          adminsOnly,
        },
      },
      {
        onSuccess: () => toast.success(`تم حفظ ${flag.key}`),
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <Card className="space-y-3 p-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span className="font-mono text-sm font-semibold" dir="ltr">
          {flag.key}
        </span>
        <Badge tone={audience.tone}>{audience.text}</Badge>
      </div>

      <Input
        label="الوصف"
        value={description}
        maxLength={500}
        disabled={!canEdit}
        onChange={(e) => setDescription(e.target.value)}
      />

      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        <label className="flex items-center gap-2 text-sm">
          <input
            type="checkbox"
            checked={isEnabled}
            disabled={!canEdit}
            onChange={(e) => setIsEnabled(e.target.checked)}
          />
          مفعّلة (المفتاح الرئيسي)
        </label>
        <label className="flex items-center gap-2 text-sm">
          <input
            type="checkbox"
            checked={adminsOnly}
            disabled={!canEdit}
            onChange={(e) => setAdminsOnly(e.target.checked)}
          />
          للأدمن فقط
        </label>
        <Input
          label="نسبة الإطلاق %"
          type="number"
          min={0}
          max={100}
          value={percentage}
          disabled={!canEdit || adminsOnly}
          onChange={(e) => setPercentage(Math.min(100, Math.max(0, Number(e.target.value) || 0)))}
        />
      </div>

      {canEdit && (
        <Button
          size="sm"
          disabled={!dirty}
          loading={save.isPending}
          onClick={handleSave}
          icon={<Save className="size-4" />}
        >
          حفظ
        </Button>
      )}
    </Card>
  );
}

function EmergencyPanel({ flags, canEdit }: { flags: FeatureFlagItem[]; canEdit: boolean }) {
  const save = useSaveFeatureFlag();
  const anyPaused = EMERGENCY.some((e) => isPaused(flags.find((f) => f.key === e.key)));

  function toggle(key: string, title: string, pause: boolean) {
    const question = pause
      ? `تأكيد: ${title}؟ هيتأثر كل المستخدمين فورًا.`
      : `رفع "${title}" وإرجاع الخدمة للمستخدمين؟`;
    if (!window.confirm(question)) return;

    save.mutate(
      { key, payload: { description: title, isEnabled: pause, rolloutPercentage: 100, adminsOnly: false } },
      {
        onSuccess: () => toast.success(pause ? `تم: ${title}` : `تم رفع: ${title}`),
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <Card className={anyPaused ? 'border-danger-300 bg-danger-50 dark:bg-nile-900' : ''}>
      <CardHeader
        title="الإيقاف الطارئ"
        subtitle={anyPaused ? '⚠️ فيه خدمة موقوفة حاليًا' : 'لو شكّيت في الأرصدة: أوقف حركة الفلوس فورًا من غير ما تُسقط الموقع'}
      />
      <ul className="divide-y divide-nile-100 dark:divide-nile-700">
        {EMERGENCY.map((e) => {
          const paused = isPaused(flags.find((f) => f.key === e.key));
          return (
            <li key={e.key} className="flex items-center justify-between gap-3 px-4 py-3">
              <div className="min-w-0">
                <p className="flex items-center gap-2 text-sm font-semibold">
                  {e.title}
                  {paused && <Badge tone="danger">موقوف</Badge>}
                </p>
                <p className="text-xs text-nile-700/70 dark:text-sand-200/70">{e.hint}</p>
              </div>
              {canEdit && (
                <Button
                  size="sm"
                  variant={paused ? 'outline' : 'danger'}
                  loading={save.isPending && save.variables?.key === e.key}
                  onClick={() => toggle(e.key, e.title, !paused)}
                  icon={<OctagonAlert className="size-4" />}
                >
                  {paused ? 'رفع الإيقاف' : 'إيقاف'}
                </Button>
              )}
            </li>
          );
        })}
      </ul>
    </Card>
  );
}

function NewFlagForm() {
  const save = useSaveFeatureFlag();
  const [key, setKey] = useState('');
  const keyValid = KEY_PATTERN.test(key) && key.length <= 100;

  function handleCreate(e: React.FormEvent) {
    e.preventDefault();
    // New flags start fully OFF - creating one must never change behaviour.
    save.mutate(
      { key, payload: { description: null, isEnabled: false, rolloutPercentage: 0, adminsOnly: false } },
      {
        onSuccess: () => {
          toast.success('تم إنشاء الميزة (مغلقة)');
          setKey('');
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <Card>
      <CardHeader title="ميزة جديدة" subtitle="تبدأ مغلقة للجميع - فعّلها بعد الإنشاء" />
      <form onSubmit={handleCreate} className="flex flex-wrap items-end gap-3 p-4">
        <div className="min-w-56 flex-1">
          <Input
            label="الاسم (إنجليزي-بشرطات)"
            dir="ltr"
            placeholder="instant-payouts"
            value={key}
            error={key && !keyValid ? 'حروف صغيرة وأرقام وشرطات فقط' : undefined}
            onChange={(e) => setKey(e.target.value.trim())}
          />
        </div>
        <Button type="submit" disabled={!keyValid} loading={save.isPending} icon={<Plus className="size-4" />}>
          إنشاء
        </Button>
      </form>
    </Card>
  );
}

export default function AdminFeatureFlagsPage() {
  const isSuperAdmin = useAuthStore((s) => s.hasRole('SuperAdmin'));
  const { data, isLoading, isError, error, refetch } = useAdminFeatureFlags();

  return (
    <div className="space-y-5">
      <div>
        <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">الميزات (Feature Flags)</h2>
        <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">
          أطلق ميزة جديدة تدريجيًا (للأدمن أولًا ثم نسبة من المستخدمين) وأوقفها فورًا لو حصلت مشكلة - من غير نشر جديد.
          التغيير بيوصل لكل المستخدمين خلال دقيقة تقريبًا.
        </p>
        {!isSuperAdmin && (
          <p className="mt-2 text-sm font-semibold text-warning-700">التعديل متاح للمشرف العام (SuperAdmin) فقط.</p>
        )}
      </div>

      {data && <EmergencyPanel flags={data} canEdit={isSuperAdmin} />}

      {isSuperAdmin && <NewFlagForm />}

      {isLoading ? (
        <Spinner />
      ) : isError ? (
        <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
      ) : !data || data.length === 0 ? (
        <EmptyState icon={<ToggleRight className="size-6 text-nile-500" />} title="مفيش ميزات متسجلة لسه" />
      ) : (
        <div className="space-y-3">
          {data.filter((f) => !EMERGENCY_KEYS.includes(f.key)).map((f) => (
            // key includes updatedAt so the row's local state resets after a successful save.
            <FlagRow key={`${f.id}-${f.updatedAt}`} flag={f} canEdit={isSuperAdmin} />
          ))}
        </div>
      )}
    </div>
  );
}
