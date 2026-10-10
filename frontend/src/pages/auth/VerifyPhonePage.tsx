import { useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import toast from 'react-hot-toast';
import { PhoneCall, ShieldCheck, ArrowRight } from 'lucide-react';
import { Card, CardHeader } from '../../components/ui/Card';
import { Input } from '../../components/ui/Input';
import { PhoneInput } from '../../components/ui/PhoneInput';
import { Button } from '../../components/ui/Button';
import { useAuthStore } from '../../store/authStore';
import { useRequestPhoneVerification, useVerifyPhoneNumber, getErrorMessage } from '../../hooks/useAuth';

const RESEND_COOLDOWN_SECONDS = 60;

export default function VerifyPhonePage() {
  const user = useAuthStore((s) => s.user);
  const navigate = useNavigate();
  const [params] = useSearchParams();

  // Present when linked from the profile page's "change number" action -
  // lets someone with an already-confirmed number go through this flow
  // again to switch to a different one, and sends them back afterwards
  // instead of the dashboard.
  const redirectTo = params.get('redirect');
  const isChangingNumber = !!redirectTo;

  const [phoneNumber, setPhoneNumber] = useState(user?.phoneNumber ?? '');
  const [code, setCode] = useState('');
  const [step, setStep] = useState<'request' | 'verify'>('request');
  const [cooldownUntil, setCooldownUntil] = useState<number | null>(null);
  const [remainingSeconds, setRemainingSeconds] = useState(0);

  const requestOtp = useRequestPhoneVerification();
  const verifyOtp = useVerifyPhoneNumber();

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

  function handleRequestOtp(e: React.FormEvent) {
    e.preventDefault();
    requestOtp.mutate(
      { phoneNumber: phoneNumber.trim() || null },
      {
        onSuccess: (result) => {
          toast.success(`تم إرسال كود التحقق إلى ${result.maskedPhoneNumber}`);
          setStep('verify');
          startCooldown();
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  function handleVerify(e: React.FormEvent) {
    e.preventDefault();
    verifyOtp.mutate(
      { phoneNumber: phoneNumber.trim(), code: code.trim() },
      {
        onSuccess: () => {
          toast.success('تم توثيق رقم الهاتف بنجاح!');
          navigate(redirectTo || '/', { replace: true });
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  if (user?.phoneNumberConfirmed && !isChangingNumber) {
    return (
      <div className="mx-auto max-w-md">
        <Card className="p-6 text-center">
          <ShieldCheck className="mx-auto size-10 text-success-600" />
          <p className="mt-3 font-display text-lg font-bold text-nile-950 dark:text-sand-50">رقم هاتفك موثّق بالفعل</p>
          <Button className="mt-5" onClick={() => navigate('/dashboard')}>
            العودة للرئيسية
          </Button>
        </Card>
      </div>
    );
  }

  return (
    <div className="mx-auto max-w-md">
      <Card>
        <CardHeader
          title={isChangingNumber ? 'تغيير رقم الهاتف' : 'توثيق رقم الهاتف'}
          subtitle="عشان توصلك إشعارات مهمة (الدفعات، مواعيد الأقساط) عبر واتساب أو SMS"
        />
        <div className="p-5">
          {step === 'request' ? (
            <form onSubmit={handleRequestOtp} className="space-y-4">
              <PhoneInput
                label="رقم الهاتف"
                required
                value={phoneNumber}
                onChange={setPhoneNumber}
                hint="اتأكد إن الرقم صحيح - هيوصلك عليه كود التحقق"
              />
              <Button
                type="submit"
                className="w-full"
                loading={requestOtp.isPending}
                icon={<PhoneCall className="size-4" />}
              >
                إرسال كود التحقق
              </Button>
            </form>
          ) : (
            <form onSubmit={handleVerify} className="space-y-4">
              <Input
                label="كود التحقق"
                required
                inputMode="numeric"
                maxLength={6}
                placeholder="123456"
                value={code}
                onChange={(e) => setCode(e.target.value)}
                hint={`تم إرسال الكود إلى ${phoneNumber} - صالح لدقائق قليلة فقط`}
              />
              <Button
                type="submit"
                className="w-full"
                loading={verifyOtp.isPending}
                icon={<ShieldCheck className="size-4" />}
              >
                تأكيد الكود
              </Button>
              <button
                type="button"
                disabled={!!cooldownUntil || requestOtp.isPending}
                onClick={() =>
                  requestOtp.mutate(
                    { phoneNumber: phoneNumber.trim() || null },
                    {
                      onSuccess: (result) => {
                        toast.success(`تم إعادة إرسال الكود إلى ${result.maskedPhoneNumber}`);
                        startCooldown();
                      },
                      onError: (err) => toast.error(getErrorMessage(err)),
                    },
                  )
                }
                className="block w-full text-center text-xs font-medium text-nile-700 dark:text-sand-200 hover:text-nile-900 dark:hover:text-sand-50 disabled:cursor-not-allowed disabled:opacity-50"
              >
                {cooldownUntil ? `إعادة الإرسال بعد ${remainingSeconds} ثانية` : 'لم يصلك الكود؟ إعادة الإرسال'}
              </button>
            </form>
          )}
        </div>
      </Card>
      <button
        onClick={() => navigate(redirectTo || '/')}
        className="mt-4 flex w-full items-center justify-center gap-1.5 text-sm font-medium text-nile-700/70 dark:text-sand-200/70 hover:text-nile-900 dark:hover:text-sand-50"
      >
        تخطي الآن
        <ArrowRight className="size-4" />
      </button>
    </div>
  );
}
