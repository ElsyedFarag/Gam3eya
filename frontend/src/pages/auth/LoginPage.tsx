import { useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import toast from 'react-hot-toast';
import { isValidPhoneNumber } from 'react-phone-number-input';
import { LogIn, Mail, Phone, Lock, ShieldCheck, MailCheck } from 'lucide-react';
import { AuthLayout } from './AuthLayout';
import { Input } from '../../components/ui/Input';
import { Button } from '../../components/ui/Button';
import { PhoneInput } from '../../components/ui/PhoneInput';
import { cx } from '../../lib/utils';
import {
  useLogin,
  useResendEmailConfirmation,
  useResendLoginTwoFactor,
  useVerifyLoginTwoFactor,
} from '../../hooks/useAuth';
import { getErrorMessage } from '../../lib/api';

const RESEND_COOLDOWN_SECONDS = 60;

// Matches the message LoginCommandHandler throws for
// EmailConfirmed == false, so the UI can offer the one relevant recovery
// action (resend the confirmation email) instead of a plain error toast.
const EMAIL_NOT_CONFIRMED_MARKER = 'تأكيد بريدك الإلكتروني';

type LoginMethod = 'email' | 'phone';

const LOGIN_METHODS: { key: LoginMethod; label: string; icon: React.ReactNode }[] = [
  { key: 'email', label: 'البريد الإلكتروني', icon: <Mail className="size-4" /> },
  { key: 'phone', label: 'رقم الموبايل', icon: <Phone className="size-4" /> },
];

/**
 * The login identifier is either an email or a phone number (the backend's
 * LoginCommand.Email accepts either - see LoginCommandHandler.ResolveUserAsync).
 * The person picks which one explicitly instead of the field guessing from
 * what's typed: guessing flipped the input between type="email"/"tel" mid-
 * typing, which is what produced mangled phone numbers. Each method now gets
 * a purpose-built field: a real email input, or a country-aware phone input
 * that always yields an international (E.164) number such as +201012345678.
 */
function LoginMethodSwitch({
  value,
  onChange,
}: {
  value: LoginMethod;
  onChange: (method: LoginMethod) => void;
}) {
  return (
    <div
      role="tablist"
      aria-label="طريقة تسجيل الدخول"
      className="grid grid-cols-2 gap-1 rounded-xl bg-nile-50 p-1 dark:bg-nile-900"
    >
      {LOGIN_METHODS.map((method) => {
        const isActive = method.key === value;
        return (
          <button
            key={method.key}
            type="button"
            role="tab"
            aria-selected={isActive}
            onClick={() => onChange(method.key)}
            className={cx(
              'flex items-center justify-center gap-2 rounded-lg px-3 py-2 text-sm font-medium transition-all',
              isActive
                ? 'bg-white text-nile-900 shadow-sm dark:bg-nile-700 dark:text-sand-50'
                : 'text-nile-700/60 hover:text-nile-900 dark:text-sand-200/60 dark:hover:text-sand-50',
            )}
          >
            {method.icon}
            {method.label}
          </button>
        );
      })}
    </div>
  );
}

export default function LoginPage() {
  const navigate = useNavigate();
  const location = useLocation();

  // Filled in when arriving straight from a just-completed registration
  // (see RegisterPage), so the person doesn't have to retype the email
  // they just confirmed still needs to go through /confirm-email first.
  const [method, setMethod] = useState<LoginMethod>('email');
  const [email, setEmail] = useState(
    (location.state as { prefillEmail?: string } | null)?.prefillEmail ?? '',
  );
  // Full international number (E.164), e.g. "+201012345678" - what
  // PhoneInput emits and what the backend's login validator accepts.
  const [phone, setPhone] = useState('');
  const [phoneError, setPhoneError] = useState('');
  const isPhoneMode = method === 'phone';
  const [password, setPassword] = useState('');
  const [code, setCode] = useState('');
  const [challengeToken, setChallengeToken] = useState<string | null>(null);
  const [maskedPhoneNumber, setMaskedPhoneNumber] = useState('');
  const [isAuthenticatorChallenge, setIsAuthenticatorChallenge] = useState(false);
  const [cooldownUntil, setCooldownUntil] = useState<number | null>(null);
  const [remainingSeconds, setRemainingSeconds] = useState(0);
  const [needsEmailConfirmation, setNeedsEmailConfirmation] = useState(false);
  const login = useLogin();
  const verifyTwoFactor = useVerifyLoginTwoFactor();
  const resendTwoFactor = useResendLoginTwoFactor();
  const resendEmailConfirmation = useResendEmailConfirmation();

  // Preserve the full path (including query string) the user was bounced
  // from, not just the pathname - a magic link like
  // "/invitations?token=.." needs its ?token to survive the round trip
  // through /login.
  const redirectFrom = (location.state as { from?: Location })?.from;
  const from = redirectFrom ? `${redirectFrom.pathname}${redirectFrom.search ?? ''}` : '/dashboard';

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
  }

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    setNeedsEmailConfirmation(false);

    if (isPhoneMode && !isValidPhoneNumber(phone || '')) {
      setPhoneError('أدخل رقم موبايل صحيح مع اختيار الدولة المناسبة');
      return;
    }

    // Emails are case-insensitive and never contain spaces; the phone is
    // already a clean international number from PhoneInput.
    const identifier = isPhoneMode ? phone : email.trim().toLowerCase();

    login.mutate(
      { email: identifier, password },
      {
        onSuccess: (result) => {
          if (result.requiresTwoFactor) {
            setChallengeToken(result.challengeToken ?? null);
            setMaskedPhoneNumber(result.maskedPhoneNumber ?? '');
            if (result.twoFactorMethod === 'Authenticator') {
              // Code comes from the user's own app - nothing was sent.
              setIsAuthenticatorChallenge(true);
              return;
            }
            setIsAuthenticatorChallenge(false);
            startCooldown();
            toast.success(`تم إرسال كود التحقق إلى ${result.maskedPhoneNumber}`);
            return;
          }
          toast.success('تم تسجيل الدخول بنجاح');
          navigate(from, { replace: true });
        },
        onError: (err) => {
          const message = getErrorMessage(err);
          toast.error(message);
          setNeedsEmailConfirmation(message.includes(EMAIL_NOT_CONFIRMED_MARKER));
        },
      },
    );
  }

  function handleChangeMethod(next: LoginMethod) {
    setMethod(next);
    setPhoneError('');
    setNeedsEmailConfirmation(false);
  }

  function handleResendEmailConfirmation() {
    resendEmailConfirmation.mutate(
      { email: email.trim().toLowerCase() },
      {
        onSuccess: () => {
          toast.success('لو الإيميل ده مسجّل عندنا، وصلك رابط تفعيل جديد.', { icon: '📧' });
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  function handleVerify(e: React.FormEvent) {
    e.preventDefault();
    if (!challengeToken) return;
    verifyTwoFactor.mutate(
      { challengeToken, code: code.trim() },
      {
        onSuccess: () => {
          toast.success('تم تسجيل الدخول بنجاح');
          navigate(from, { replace: true });
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  function handleResend() {
    if (!challengeToken) return;
    resendTwoFactor.mutate(
      { challengeToken },
      {
        onSuccess: (result) => {
          toast.success(`تم إعادة إرسال الكود إلى ${result.maskedPhoneNumber}`);
          startCooldown();
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  if (challengeToken) {
    return (
      <AuthLayout
        title="خطوة أخيرة 🔐"
        subtitle={
          isAuthenticatorChallenge
            ? 'افتح تطبيق المصادقة وأدخل الكود الظاهر'
            : `بعتنالك كود تحقق على ${maskedPhoneNumber}`
        }
      >
        <form onSubmit={handleVerify} className="space-y-4">
          <Input
            label="كود التحقق"
            required
            inputMode="numeric"
            maxLength={isAuthenticatorChallenge ? 24 : 6}
            autoComplete="one-time-code"
            placeholder={isAuthenticatorChallenge ? '123456' : '123456'}
            value={code}
            onChange={(e) => setCode(e.target.value)}
            hint={
              isAuthenticatorChallenge
                ? 'كود من 6 أرقام، أو كود استرداد لو مفيش معاك التطبيق'
                : 'صالح لدقائق قليلة فقط'
            }
          />
          <Button
            type="submit"
            className="w-full"
            loading={verifyTwoFactor.isPending}
            icon={<ShieldCheck className="size-4" />}
          >
            تأكيد وتسجيل الدخول
          </Button>
          {!isAuthenticatorChallenge && (
          <button
            type="button"
            disabled={!!cooldownUntil || resendTwoFactor.isPending}
            onClick={handleResend}
            className="block w-full text-center text-xs font-medium text-nile-700 dark:text-sand-200 hover:text-nile-900 dark:hover:text-sand-50 disabled:cursor-not-allowed disabled:opacity-50"
          >
            {cooldownUntil ? `إعادة الإرسال بعد ${remainingSeconds} ثانية` : 'لم يصلك الكود؟ إعادة الإرسال'}
          </button>
          )}
          <button
            type="button"
            onClick={() => {
              setChallengeToken(null);
              setIsAuthenticatorChallenge(false);
              setCode('');
            }}
            className="block w-full text-center text-xs font-medium text-nile-700/70 dark:text-sand-200/70 hover:text-nile-900 dark:hover:text-sand-50"
          >
            رجوع لتسجيل الدخول
          </button>
        </form>
      </AuthLayout>
    );
  }

  return (
    <AuthLayout title="أهلاً بيك تاني 👋" subtitle="سجّل دخولك عشان تكمل إدارة جمعياتك">
      <form onSubmit={handleSubmit} className="space-y-4">
        <LoginMethodSwitch value={method} onChange={handleChangeMethod} />
        {isPhoneMode ? (
          <PhoneInput
            key="login-phone"
            label="رقم الموبايل"
            required
            autoFocus
            name="phone"
            autoComplete="username tel"
            value={phone}
            onChange={(value) => {
              setPhone(value);
              if (phoneError) setPhoneError('');
            }}
            error={phoneError}
            hint="اختر الدولة واكتب رقمك بدون كود الدولة"
          />
        ) : (
          <Input
            key="login-email"
            label="البريد الإلكتروني"
            type="email"
            name="email"
            inputMode="email"
            autoComplete="username email"
            autoCapitalize="none"
            autoCorrect="off"
            spellCheck={false}
            enterKeyHint="next"
            dir="ltr"
            required
            placeholder="you@example.com"
            value={email}
            // Emails never contain whitespace - strip it as it's typed/pasted.
            onChange={(e) => setEmail(e.target.value.replace(/\s/g, ''))}
            icon={<Mail />}
            className="text-left"
          />
        )}
        <div>
          <Input
            label="كلمة المرور"
            type="password"
            required
            placeholder="••••••••"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            icon={<Lock />}
          />
          <div className="mt-2 text-left">
            <Link to="/forgot-password" className="text-xs font-medium text-nile-700 dark:text-sand-200 hover:text-nile-900 dark:hover:text-sand-50">
              نسيت كلمة المرور؟
            </Link>
          </div>
        </div>
        <Button type="submit" className="w-full" loading={login.isPending} icon={<LogIn className="size-4" />}>
          تسجيل الدخول
        </Button>
        {needsEmailConfirmation && !isPhoneMode && (
          <button
            type="button"
            onClick={handleResendEmailConfirmation}
            disabled={resendEmailConfirmation.isPending || !email}
            className="flex w-full items-center justify-center gap-1.5 rounded-lg bg-nile-50 dark:bg-nile-800 p-2.5 text-xs font-semibold text-nile-800 dark:text-sand-100 hover:bg-nile-100 dark:hover:bg-nile-700 disabled:cursor-not-allowed disabled:opacity-50"
          >
            <MailCheck className="size-4" />
            إعادة إرسال رابط تأكيد البريد الإلكتروني
          </button>
        )}
      </form>
      <p className="mt-6 text-center text-sm text-nile-700/70 dark:text-sand-200/70">
        مفيش حساب لسه؟{' '}
        <Link to="/register" className="font-semibold text-nile-800 dark:text-sand-100 hover:text-nile-950 dark:hover:text-sand-50">
          سجّل واحد جديد
        </Link>
      </p>
    </AuthLayout>
  );
}
