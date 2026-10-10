import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import toast from 'react-hot-toast';
import {
  User,
  Mail,
  Phone,
  ShieldCheck,
  ShieldAlert,
  Bell,
  MessageSquareWarning,
  KeyRound,
  Save,
  Lock,
  Camera,
  Trash2,
  Smartphone,
  Download,
  AlertTriangle,
  IdCard,
  Upload,
} from 'lucide-react';
import { Card, CardHeader, Badge } from '../../components/ui/Card';
import { Input } from '../../components/ui/Input';
import { Button } from '../../components/ui/Button';
import { ConfirmDialog } from '../../components/ui/Feedback';
import {
  useMyProfile,
  useUpdateMyProfile,
  useUploadMyAvatar,
  useRemoveMyAvatar,
  useChangePassword,
  useLogout,
  downloadMyDataExport,
  useRequestAccountDeletion,
  getErrorMessage,
} from '../../hooks/useAuth';
import {
  isPushSupported,
  useVapidPublicKey,
  enablePushNotifications,
  disablePushNotifications,
  getPushSubscriptionStatus,
} from '../../hooks/usePushNotifications';
import { useMyKycStatus, useSubmitKyc } from '../../hooks/useKyc';
import { getAssetUrl } from '../../lib/api';
import { formatDate, initials } from '../../lib/utils';
import type { UserProfile } from '../../lib/types';

// Mirrors UploadProfilePictureCommandValidator on the backend - checked
// here too so a bad file gets an instant, translated message instead of
// a round trip just to find out the API rejected it.
const MAX_AVATAR_SIZE_BYTES = 2 * 1024 * 1024;
const ACCEPTED_AVATAR_TYPES = ['image/jpeg', 'image/png', 'image/webp'];

function AvatarUploader({ profile }: { profile: UserProfile }) {
  const uploadAvatar = useUploadMyAvatar();
  const removeAvatar = useRemoveMyAvatar();
  const fileInputRef = useRef<HTMLInputElement>(null);

  const avatarUrl = getAssetUrl(profile.profilePictureUrl);
  const busy = uploadAvatar.isPending || removeAvatar.isPending;

  function handleFileChange(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    e.target.value = ''; // allow re-selecting the same file later
    if (!file) return;

    if (!ACCEPTED_AVATAR_TYPES.includes(file.type)) {
      toast.error('صيغة الصورة غير مدعومة. الصيغ المسموح بها: JPG، PNG، WebP');
      return;
    }
    if (file.size > MAX_AVATAR_SIZE_BYTES) {
      toast.error('حجم الصورة أكبر من 2 ميجابايت');
      return;
    }

    uploadAvatar.mutate(file, {
      onSuccess: () => toast.success('تم تحديث الصورة الشخصية'),
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  }

  function handleRemove() {
    removeAvatar.mutate(undefined, {
      onSuccess: () => toast.success('تم حذف الصورة الشخصية'),
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  }

  return (
    <div className="flex items-center gap-4 px-5 pt-5">
      <div className="relative shrink-0">
        <div className="flex size-16 items-center justify-center overflow-hidden rounded-full bg-nile-800 text-lg font-semibold text-white">
          {avatarUrl ? (
            <img src={avatarUrl} alt="الصورة الشخصية" className="size-full object-cover" />
          ) : (
            initials(profile.firstName, profile.lastName)
          )}
        </div>
        <button
          type="button"
          onClick={() => fileInputRef.current?.click()}
          disabled={busy}
          className="absolute -bottom-1 -left-1 flex size-6 items-center justify-center rounded-full border-2 border-white bg-nile-800 text-white shadow-sm transition-colors hover:bg-nile-900 disabled:opacity-50 dark:border-nile-900"
          aria-label="تغيير الصورة الشخصية"
        >
          <Camera className="size-3.5" />
        </button>
        <input
          ref={fileInputRef}
          type="file"
          accept={ACCEPTED_AVATAR_TYPES.join(',')}
          className="hidden"
          onChange={handleFileChange}
        />
      </div>
      <div className="flex flex-col gap-1">
        <Button
          type="button"
          size="sm"
          variant="outline"
          disabled={busy}
          loading={uploadAvatar.isPending}
          icon={<Camera className="size-3.5" />}
          onClick={() => fileInputRef.current?.click()}
        >
          {avatarUrl ? 'تغيير الصورة' : 'رفع صورة'}
        </Button>
        {avatarUrl && (
          <Button
            type="button"
            size="sm"
            variant="ghost"
            disabled={busy}
            loading={removeAvatar.isPending}
            icon={<Trash2 className="size-3.5" />}
            onClick={handleRemove}
          >
            حذف الصورة
          </Button>
        )}
      </div>
    </div>
  );
}

/// Small labeled on/off switch - there's no shared Switch component in the
/// UI kit yet, and this is the only place that needs one so far.
/**
 * Independent of the form above (and of ExternalNotificationsEnabled on
 * the server) - toggling this makes an immediate browser + API call
 * rather than waiting for "حفظ التعديلات", since a push subscription is
 * this specific browser's own state, not a profile field to save
 * alongside name/email.
 */
function PushNotificationToggle() {
  const supported = isPushSupported();
  const { data: vapidPublicKey } = useVapidPublicKey();
  const [subscribed, setSubscribed] = useState(false);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (!supported) return;
    getPushSubscriptionStatus().then(setSubscribed);
  }, [supported]);

  async function handleChange(next: boolean) {
    if (busy) return;
    setBusy(true);

    try {
      if (next) {
        if (!vapidPublicKey) {
          toast.error('الإشعارات الفورية غير متاحة حاليًا');
          return;
        }

        const result = await enablePushNotifications(vapidPublicKey);
        if (result === 'granted') {
          setSubscribed(true);
          toast.success('تم تفعيل الإشعارات الفورية على هذا الجهاز');
        } else if (result === 'denied') {
          toast.error('تم رفض إذن الإشعارات من إعدادات المتصفح');
        } else {
          toast.error('المتصفح لا يدعم الإشعارات الفورية');
        }
      } else {
        await disablePushNotifications();
        setSubscribed(false);
        toast.success('تم إيقاف الإشعارات الفورية على هذا الجهاز');
      }
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setBusy(false);
    }
  }

  if (!supported) return null;

  return (
    <ToggleRow
      label="إشعارات فورية على هذا الجهاز"
      hint="تصلك تنبيهات حتى لو التطبيق مقفول - خاصة بهذا المتصفح فقط"
      icon={<Smartphone />}
      checked={subscribed}
      onChange={handleChange}
    />
  );
}

function ToggleRow({
  label,
  hint,
  icon,
  checked,
  onChange,
}: {
  label: string;
  hint?: string;
  icon: React.ReactNode;
  checked: boolean;
  onChange: (value: boolean) => void;
}) {
  return (
    <label className="flex cursor-pointer items-start justify-between gap-4 rounded-xl border border-nile-100 dark:border-nile-800 px-4 py-3.5">
      <div className="flex items-start gap-3">
        <span className="mt-0.5 text-nile-700/50 dark:text-sand-200/50 [&>svg]:size-[18px]">{icon}</span>
        <div>
          <p className="text-sm font-medium text-nile-900 dark:text-sand-100">{label}</p>
          {hint && <p className="mt-0.5 text-xs text-nile-700/60 dark:text-sand-200/60">{hint}</p>}
        </div>
      </div>
      <span className="relative mt-0.5 inline-flex shrink-0 items-center">
        <input
          type="checkbox"
          className="peer sr-only"
          checked={checked}
          onChange={(e) => onChange(e.target.checked)}
        />
        <span className="block h-6 w-11 rounded-full bg-nile-200 dark:bg-nile-700 transition-colors peer-checked:bg-nile-800 dark:peer-checked:bg-nile-500" />
        <span className="absolute right-0.5 size-5 rounded-full bg-white dark:bg-nile-900 shadow transition-transform peer-checked:-translate-x-5" />
      </span>
    </label>
  );
}

function ProfileForm() {
  const { data: profile, isLoading } = useMyProfile();
  const updateProfile = useUpdateMyProfile();

  const [firstName, setFirstName] = useState('');
  const [lastName, setLastName] = useState('');
  const [externalNotificationsEnabled, setExternalNotificationsEnabled] = useState(true);
  const [smsFallbackEnabled, setSmsFallbackEnabled] = useState(false);

  // Seed local form state once the profile loads (and again if it's
  // refetched from elsewhere) - a plain useState default can't do this
  // since the query is still loading on first render.
  useEffect(() => {
    if (!profile) return;
    setFirstName(profile.firstName);
    setLastName(profile.lastName);
    setExternalNotificationsEnabled(profile.externalNotificationsEnabled);
    setSmsFallbackEnabled(profile.smsFallbackEnabled);
  }, [profile]);

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    updateProfile.mutate(
      {
        firstName: firstName.trim(),
        lastName: lastName.trim(),
        externalNotificationsEnabled,
        smsFallbackEnabled,
      },
      {
        onSuccess: () => toast.success('تم تحديث الملف الشخصي بنجاح'),
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  if (isLoading || !profile) {
    return (
      <Card>
        <div className="p-8 text-center text-sm text-nile-700/70 dark:text-sand-200/70">جاري التحميل...</div>
      </Card>
    );
  }

  return (
    <Card>
      <CardHeader
        title="البيانات الشخصية"
        subtitle={`عضو منذ ${formatDate(profile.createdAt)}`}
      />
      <AvatarUploader profile={profile} />
      <form onSubmit={handleSubmit} className="space-y-5 p-5">
        <div className="grid gap-4 sm:grid-cols-2">
          <Input
            label="الاسم الأول"
            required
            icon={<User />}
            value={firstName}
            onChange={(e) => setFirstName(e.target.value)}
          />
          <Input
            label="اسم العائلة"
            required
            icon={<User />}
            value={lastName}
            onChange={(e) => setLastName(e.target.value)}
          />
        </div>

        <div>
          <Input
            label="البريد الإلكتروني"
            type="email"
            disabled
            icon={<Mail />}
            value={profile.email}
            hint="لا يمكن تغيير البريد الإلكتروني حاليًا"
          />
        </div>

        <div>
          <Input
            label="رقم الهاتف"
            disabled
            icon={<Phone />}
            value={profile.phoneNumber ?? 'لم يتم إضافة رقم بعد'}
          />
          <div className="mt-2 flex items-center justify-between">
            {profile.phoneNumberConfirmed ? (
              <Badge tone="success" dot={false}>
                <ShieldCheck className="size-3" />
                موثّق
              </Badge>
            ) : (
              <Badge tone="warning" dot={false}>
                <ShieldAlert className="size-3" />
                غير موثّق
              </Badge>
            )}
            <Link
              to="/verify-phone?redirect=/profile"
              className="text-xs font-semibold text-nile-800 dark:text-sand-100 hover:text-nile-950 dark:hover:text-sand-50"
            >
              {profile.phoneNumber ? 'تغيير رقم الهاتف' : 'إضافة رقم هاتف'}
            </Link>
          </div>
        </div>

        <div className="space-y-3 pt-2">
          <p className="text-xs font-semibold uppercase tracking-wide text-nile-700/50 dark:text-sand-200/50">تفضيلات الإشعارات</p>
          <ToggleRow
            label="إشعارات واتساب/SMS"
            hint="تنبيهات الدفعات ومواعيد الأقساط عبر واتساب أو رسالة نصية"
            icon={<Bell />}
            checked={externalNotificationsEnabled}
            onChange={setExternalNotificationsEnabled}
          />
          <ToggleRow
            label="السماح بالرجوع لـ SMS"
            hint="لو تعذّر إرسال واتساب، تُرسل رسالة SMS بديلة (قد يكون لها تكلفة)"
            icon={<MessageSquareWarning />}
            checked={smsFallbackEnabled}
            onChange={setSmsFallbackEnabled}
          />
          <PushNotificationToggle />
        </div>

        <Button type="submit" className="w-full" loading={updateProfile.isPending} icon={<Save className="size-4" />}>
          حفظ التعديلات
        </Button>
      </form>
    </Card>
  );
}

function ChangePasswordForm() {
  const changePassword = useChangePassword();

  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (newPassword !== confirmPassword) {
      toast.error('كلمتا المرور الجديدتين غير متطابقتين');
      return;
    }
    changePassword.mutate(
      { currentPassword, newPassword, confirmPassword },
      {
        onSuccess: () => {
          toast.success('تم تغيير كلمة المرور - برجاء تسجيل الدخول مرة أخرى');
          // useChangePassword already clears the session; the route guard
          // (ProtectedRoute) picks that up and redirects to /login on its
          // own re-render, so no explicit navigate() is needed here.
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <Card>
      <CardHeader title="تغيير كلمة المرور" subtitle="هيتم تسجيل خروجك من كل الأجهزة بعد التغيير" />
      <form onSubmit={handleSubmit} className="space-y-4 p-5">
        <Input
          label="كلمة المرور الحالية"
          type="password"
          required
          icon={<Lock />}
          value={currentPassword}
          onChange={(e) => setCurrentPassword(e.target.value)}
        />
        <Input
          label="كلمة المرور الجديدة"
          type="password"
          required
          icon={<KeyRound />}
          value={newPassword}
          onChange={(e) => setNewPassword(e.target.value)}
          hint="8 أحرف على الأقل، وتحتوي على حرف كبير وصغير ورقم"
        />
        <Input
          label="تأكيد كلمة المرور الجديدة"
          type="password"
          required
          icon={<KeyRound />}
          value={confirmPassword}
          onChange={(e) => setConfirmPassword(e.target.value)}
        />
        <Button
          type="submit"
          variant="secondary"
          className="w-full"
          loading={changePassword.isPending}
          icon={<KeyRound className="size-4" />}
        >
          تغيير كلمة المرور
        </Button>
      </form>
    </Card>
  );
}

export default function ProfilePage() {
  return (
    <div className="mx-auto max-w-lg space-y-6">
      <ProfileForm />
      <KycCard />
      <ChangePasswordForm />
      <DangerZoneCard />
    </div>
  );
}

/**
 * National ID front/back upload for identity verification. Purely
 * informational/self-service on this page - nothing in the group
 * creation/joining flow currently checks KycStatus (see this feature's
 * scope note: enforcement wasn't wired into those flows in this pass),
 * so submitting here doesn't unlock anything yet on its own.
 */
function KycCard() {
  const { data: status, isLoading } = useMyKycStatus();
  const submitKyc = useSubmitKyc();
  const [front, setFront] = useState<File | null>(null);
  const [back, setBack] = useState<File | null>(null);
  const [fullNameOnId, setFullNameOnId] = useState('');

  if (isLoading) return null;

  const value = status?.status ?? 'NotSubmitted';

  const statusBadge: Record<string, { label: string; tone: 'neutral' | 'success' | 'warning' | 'danger' }> = {
    NotSubmitted: { label: 'لم يتم التوثيق', tone: 'neutral' },
    Pending: { label: 'قيد المراجعة', tone: 'warning' },
    Approved: { label: 'تم التوثيق', tone: 'success' },
    Rejected: { label: 'مرفوض', tone: 'danger' },
  };

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!front || !back) {
      toast.error('يرجى رفع صورتي البطاقة (الوجه الأمامي والخلفي)');
      return;
    }

    submitKyc.mutate(
      { front, back, fullNameOnId: fullNameOnId || undefined },
      {
        onSuccess: () => {
          toast.success('تم إرسال طلب التوثيق للمراجعة');
          setFront(null);
          setBack(null);
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <Card>
      <CardHeader
        title={
          <span className="flex items-center gap-2">
            <IdCard className="size-4" />
            توثيق الهوية (KYC)
          </span>
        }
        action={<Badge tone={statusBadge[value].tone}>{statusBadge[value].label}</Badge>}
      />
      <div className="space-y-4 p-5">
        {value === 'Rejected' && status?.rejectionReason && (
          <div className="rounded-xl border border-danger-100 bg-danger-100/40 px-4 py-3 text-sm text-danger-600 dark:border-danger-600/30 dark:bg-danger-600/10 dark:text-danger-100">
            سبب الرفض: {status.rejectionReason}
          </div>
        )}

        {value === 'Approved' ? (
          <p className="text-sm text-nile-700/70 dark:text-sand-200/70">
            تم توثيق هويتك بنجاح في {status?.reviewedAt ? formatDate(status.reviewedAt) : ''}.
          </p>
        ) : value === 'Pending' ? (
          <p className="text-sm text-nile-700/70 dark:text-sand-200/70">
            طلبك قيد المراجعة من الإدارة - هنبلغك فور اتخاذ قرار.
          </p>
        ) : (
          <form onSubmit={handleSubmit} className="space-y-4">
            <p className="text-sm text-nile-700/60 dark:text-sand-200/60">
              ارفع صورة واضحة للوجهين الأمامي والخلفي من بطاقة الرقم القومي.
              التوثيق مطلوب لإنشاء أو الانضمام لجمعية بقيمة مساهمة كبيرة.
            </p>
            <Input
              label="الاسم كما هو مكتوب على البطاقة"
              value={fullNameOnId}
              onChange={(e) => setFullNameOnId(e.target.value)}
            />
            <div className="grid grid-cols-2 gap-3">
              <KycFileInput label="الوجه الأمامي" file={front} onChange={setFront} />
              <KycFileInput label="الوجه الخلفي" file={back} onChange={setBack} />
            </div>
            <Button type="submit" loading={submitKyc.isPending} icon={<Upload className="size-3.5" />}>
              إرسال للمراجعة
            </Button>
          </form>
        )}
      </div>
    </Card>
  );
}

function KycFileInput({
  label,
  file,
  onChange,
}: {
  label: string;
  file: File | null;
  onChange: (file: File | null) => void;
}) {
  const inputRef = useRef<HTMLInputElement>(null);

  return (
    <div>
      <button
        type="button"
        onClick={() => inputRef.current?.click()}
        className="flex h-24 w-full flex-col items-center justify-center gap-1.5 rounded-xl border-2 border-dashed border-nile-200 text-xs text-nile-700/60 hover:border-nile-400 dark:border-nile-700 dark:text-sand-200/60 dark:hover:border-nile-500"
      >
        <IdCard className="size-5" />
        {file ? file.name : label}
      </button>
      <input
        ref={inputRef}
        type="file"
        accept="image/jpeg,image/png,image/webp"
        className="hidden"
        onChange={(e) => onChange(e.target.files?.[0] ?? null)}
      />
    </div>
  );
}

/**
 * Data export (GDPR portability) + account deletion (GDPR erasure,
 * adapted to this app's "financial records are never deleted" rule -
 * see RequestAccountDeletionCommand's doc comment for what "deletion"
 * actually means here). Kept in its own Card, visually separated with
 * the danger-tone border, since these are the two most consequential
 * actions on this whole page.
 */
function DangerZoneCard() {
  const navigate = useNavigate();
  const logout = useLogout();
  const [exporting, setExporting] = useState(false);
  const [confirmOpen, setConfirmOpen] = useState(false);
  const deleteAccount = useRequestAccountDeletion();

  async function handleExport() {
    setExporting(true);
    try {
      await downloadMyDataExport();
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setExporting(false);
    }
  }

  function handleDelete() {
    deleteAccount.mutate(undefined, {
      onSuccess: () => {
        toast.success('تم حذف بيانات حسابك');
        logout();
        navigate('/login', { replace: true });
      },
      onError: (err) => {
        // The 400 case here carries the specific blocking reasons
        // (unpaid installments, active guarantorship, ...) already
        // joined into one message by getErrorMessage - shown as-is
        // rather than a generic "failed" toast, since the user needs
        // to know exactly what to resolve first.
        toast.error(getErrorMessage(err));
        setConfirmOpen(false);
      },
    });
  }

  return (
    <>
      <Card className="!border-danger-100 dark:!border-danger-600/30">
        <CardHeader
          title={
            <span className="flex items-center gap-2">
              <AlertTriangle className="size-4 text-danger-600" />
              منطقة الخطر
            </span>
          }
        />
        <div className="space-y-3 p-5">
          <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-nile-100 px-4 py-3.5 dark:border-nile-800">
            <div>
              <p className="text-sm font-medium text-nile-900 dark:text-sand-100">تصدير بياناتي</p>
              <p className="mt-0.5 text-xs text-nile-700/60 dark:text-sand-200/60">
                ملف JSON فيه كل بياناتك: الجمعيات، الدفعات، الأقساط، والسحوبات
              </p>
            </div>
            <Button variant="outline" size="sm" loading={exporting} icon={<Download className="size-3.5" />} onClick={handleExport}>
              تحميل
            </Button>
          </div>

          <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-danger-100 px-4 py-3.5 dark:border-danger-600/30">
            <div>
              <p className="text-sm font-medium text-nile-900 dark:text-sand-100">حذف حسابي</p>
              <p className="mt-0.5 text-xs text-nile-700/60 dark:text-sand-200/60">
                إجراء نهائي - هيمنعك من الدخول للحساب ده تاني
              </p>
            </div>
            <Button variant="danger" size="sm" icon={<Trash2 className="size-3.5" />} onClick={() => setConfirmOpen(true)}>
              حذف الحساب
            </Button>
          </div>
        </div>
      </Card>

      <ConfirmDialog
        open={confirmOpen}
        onClose={() => setConfirmOpen(false)}
        onConfirm={handleDelete}
        title="تأكيد حذف الحساب"
        description="هيتم حذف بياناتك الشخصية (الاسم، الإيميل، رقم الهاتف) نهائيًا. لو عندك التزامات مالية نشطة في أي جمعية، الحذف هيترفض ويوضحلك السبب."
        confirmLabel="احذف حسابي"
        danger
        loading={deleteAccount.isPending}
      />
    </>
  );
}
