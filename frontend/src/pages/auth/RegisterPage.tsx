import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import toast from 'react-hot-toast';
import { UserPlus, ShieldCheck, ArrowRight, MailCheck } from 'lucide-react';
import { AuthLayout } from './AuthLayout';
import { Input } from '../../components/ui/Input';
import { PhoneInput } from '../../components/ui/PhoneInput';
import { Button } from '../../components/ui/Button';
import {
  useRegister,
  useResendRegistrationPhoneOtp,
  useVerifyRegistrationPhone,
} from '../../hooks/useAuth';
import { getErrorMessage } from '../../lib/api';
import type { RegisterResult } from '../../lib/types';

const RESEND_COOLDOWN_SECONDS = 60;

export default function RegisterPage() {
  const [form, setForm] = useState({
    firstName: '',
    lastName: '',
    email: '',
    phoneNumber: '',
    password: '',
  });
  const [acceptTerms, setAcceptTerms] = useState(false);
  const navigate = useNavigate();
  const register = useRegister();

  // Once registration succeeds we stay on this same page and move to the
  // phone-OTP step inline, instead of navigating to a separate
  // /verify-phone route - registering no longer starts a session, so that
  // route (which requires one) isn't reachable at this point anyway.
  const [account, setAccount] = useState<RegisterResult | null>(null);

  function update<K extends keyof typeof form>(key: K, value: string) {
    setForm((f) => ({ ...f, [key]: value }));
  }

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    register.mutate(
      { ...form, acceptTerms },
      {
        onSuccess: (result) => {
          setAccount(result);
          if (!result.phoneOtpSent) {
            toast('تعذر إرسال كود التحقق - جرّب إعادة الإرسال', { icon: '⚠️' });
          }
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  if (account) {
    return (
      <AuthLayout title="خطوة أخيرة 📱" subtitle="أكّد رقم هاتفك عشان نقفل تسجيل حسابك">
        <RegistrationPhoneStep
          account={account}
          onDone={() => navigate('/login', { replace: true, state: { prefillEmail: account.email } })}
        />
      </AuthLayout>
    );
  }

  return (
    <AuthLayout title="ابدأ دلوقتي 🚀" subtitle="اعمل حساب جديد وابدأ تنظم جمعيتك">
      <form onSubmit={handleSubmit} className="space-y-4">
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <Input
            label="الاسم الأول"
            required
            value={form.firstName}
            onChange={(e) => update('firstName', e.target.value)}
          />
          <Input
            label="الاسم الأخير"
            required
            value={form.lastName}
            onChange={(e) => update('lastName', e.target.value)}
          />
        </div>
        <Input
          label="البريد الإلكتروني"
          type="email"
          required
          value={form.email}
          onChange={(e) => update('email', e.target.value)}
        />
        <PhoneInput
          label="رقم الهاتف"
          required
          value={form.phoneNumber}
          onChange={(value) => update('phoneNumber', value)}
        />
        <Input
          label="كلمة المرور"
          type="password"
          required
          hint="8 أحرف على الأقل، فيها حرف كبير وحرف صغير ورقم"
          value={form.password}
          onChange={(e) => update('password', e.target.value)}
        />
        <label className="flex cursor-pointer items-start gap-2 text-sm text-nile-800 dark:text-sand-100">
          <input
            type="checkbox"
            required
            checked={acceptTerms}
            onChange={(e) => setAcceptTerms(e.target.checked)}
            className="mt-0.5 size-4 rounded border-nile-200 dark:border-nile-700 text-nile-900 dark:text-sand-100 focus:ring-nile-400"
          />
          <span>
            أوافق على{' '}
            <Link to="/terms" target="_blank" rel="noopener" className="font-semibold text-nile-900 dark:text-sand-100 underline hover:text-nile-950 dark:hover:text-sand-50">
              الشروط والأحكام وسياسة الخصوصية
            </Link>
          </span>
        </label>
        <Button
          type="submit"
          className="w-full"
          loading={register.isPending}
          disabled={!acceptTerms}
          icon={<UserPlus className="size-4" />}
        >
          إنشاء الحساب
        </Button>
      </form>
      <p className="mt-6 text-center text-sm text-nile-700/70 dark:text-sand-200/70">
        عندك حساب بالفعل؟{' '}
        <Link to="/login" className="font-semibold text-nile-800 dark:text-sand-100 hover:text-nile-950 dark:hover:text-sand-50">
          سجّل دخولك
        </Link>
      </p>
    </AuthLayout>
  );
}

/// Inline second step, rendered in place of the form once registration
/// succeeds. Purely OTP-driven (no session/bearer token yet), then hands
/// off to /login where the account still needs its confirmed email
/// before it can actually sign in.
function RegistrationPhoneStep({
  account,
  onDone,
}: {
  account: RegisterResult;
  onDone: () => void;
}) {
  const [code, setCode] = useState('');
  const [cooldownUntil, setCooldownUntil] = useState<number | null>(null);
  const [remainingSeconds, setRemainingSeconds] = useState(0);

  const verifyPhone = useVerifyRegistrationPhone();
  const resendOtp = useResendRegistrationPhoneOtp();

  function startCooldown() {
    const until = Date.now() + RESEND_COOLDOWN_SECONDS * 1000;
    setCooldownUntil(until);
    setRemainingSeconds(RESEND_COOLDOWN_SECONDS);

    const interval = setInterval(() => {
      const secondsLeft = Math.max(0, Math.round((until - Date.now()) / 1000));
      setRemainingSeconds(secondsLeft);
      if (secondsLeft <= 0) {
        clearInterval(interval);
        setCooldownUntil(null);
      }
    }, 1000);

    return interval;
  }

  // The OTP from registration was already sent server-side (see
  // RegisterCommandHandler) - start the same resend cooldown here as if
  // the user had just triggered it themselves, so the resend button
  // isn't immediately usable for a code that's still fresh.
  useEffect(() => {
    if (!account.phoneOtpSent) return;
    const interval = startCooldown();
    return () => clearInterval(interval);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [account.userId]);

  function finishWithEmailPrompt() {
    toast.success('تم إنشاء حسابك بنجاح! راجع بريدك الإلكتروني لتأكيد الحساب ثم سجّل الدخول.', {
      icon: '📧',
      duration: 6000,
    });
    onDone();
  }

  function handleVerify(e: React.FormEvent) {
    e.preventDefault();
    verifyPhone.mutate(
      { userId: account.userId, phoneNumber: account.phoneNumber, code: code.trim() },
      {
        onSuccess: () => {
          toast.success('تم توثيق رقم الهاتف بنجاح!');
          finishWithEmailPrompt();
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  function handleResend() {
    resendOtp.mutate(
      { userId: account.userId },
      {
        onSuccess: (result) => {
          toast.success(`تم إرسال كود التحقق إلى ${result.maskedPhoneNumber}`);
          startCooldown();
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <div className="space-y-4">
      <form onSubmit={handleVerify} className="space-y-4">
        <Input
          label="كود التحقق"
          required
          inputMode="numeric"
          maxLength={6}
          placeholder="123456"
          value={code}
          onChange={(e) => setCode(e.target.value)}
          hint={`تم إرسال الكود إلى ${account.phoneNumber} - صالح لدقائق قليلة فقط`}
        />
        <Button
          type="submit"
          className="w-full"
          loading={verifyPhone.isPending}
          icon={<ShieldCheck className="size-4" />}
        >
          تأكيد الكود
        </Button>
        <button
          type="button"
          disabled={!!cooldownUntil || resendOtp.isPending}
          onClick={handleResend}
          className="block w-full text-center text-xs font-medium text-nile-700 dark:text-sand-200 hover:text-nile-900 dark:hover:text-sand-50 disabled:cursor-not-allowed disabled:opacity-50"
        >
          {cooldownUntil ? `إعادة الإرسال بعد ${remainingSeconds} ثانية` : 'لم يصلك الكود؟ إعادة الإرسال'}
        </button>
      </form>
      <button
        onClick={finishWithEmailPrompt}
        className="flex w-full items-center justify-center gap-1.5 text-sm font-medium text-nile-700/70 dark:text-sand-200/70 hover:text-nile-900 dark:hover:text-sand-50"
      >
        تخطي الآن وتأكيد لاحقًا
        <ArrowRight className="size-4" />
      </button>
      <p className="flex items-start gap-1.5 rounded-lg bg-nile-50 dark:bg-nile-800 p-3 text-xs leading-relaxed text-nile-700 dark:text-sand-200">
        <MailCheck className="mt-0.5 size-4 shrink-0" />
        <span>محتاجين كمان تأكيد بريدك الإلكتروني ({account.email}) قبل ما تقدر تسجّل دخولك - هنبعتلك رسالة فيها رابط التفعيل.</span>
      </p>
    </div>
  );
}
