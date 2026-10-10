import { useState } from 'react';
import toast from 'react-hot-toast';
import { ShieldCheck, ShieldOff, KeyRound, Lock } from 'lucide-react';
import { Card, CardHeader } from '../../components/ui/Card';
import { Input } from '../../components/ui/Input';
import { Button } from '../../components/ui/Button';
import AuthenticatorCard from '../../components/settings/AuthenticatorCard';
import ActiveSessionsCard from '../../components/settings/ActiveSessionsCard';
import {
  useConfirmEnableTwoFactor,
  useDisableTwoFactor,
  useEnableTwoFactor,
  useTwoFactorStatus,
  getErrorMessage,
} from '../../hooks/useAuth';

export default function SecuritySettingsPage() {
  const { data: status, isLoading, refetch } = useTwoFactorStatus();

  const enableTwoFactor = useEnableTwoFactor();
  const confirmEnable = useConfirmEnableTwoFactor();
  const disableTwoFactor = useDisableTwoFactor();

  const [enableStep, setEnableStep] = useState<'idle' | 'awaiting-code'>('idle');
  const [maskedPhoneNumber, setMaskedPhoneNumber] = useState('');
  const [enableCode, setEnableCode] = useState('');
  const [disablePassword, setDisablePassword] = useState('');

  function handleStartEnable() {
    enableTwoFactor.mutate(undefined, {
      onSuccess: (result) => {
        setMaskedPhoneNumber(result.maskedPhoneNumber);
        setEnableStep('awaiting-code');
        toast.success(`تم إرسال كود التفعيل إلى ${result.maskedPhoneNumber}`);
      },
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  }

  function handleConfirmEnable(e: React.FormEvent) {
    e.preventDefault();
    confirmEnable.mutate(
      { code: enableCode.trim() },
      {
        onSuccess: () => {
          toast.success('تم تفعيل المصادقة الثنائية بنجاح!');
          setEnableStep('idle');
          setEnableCode('');
          refetch();
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  function handleDisable(e: React.FormEvent) {
    e.preventDefault();
    disableTwoFactor.mutate(
      { password: disablePassword },
      {
        onSuccess: () => {
          toast.success('تم إيقاف المصادقة الثنائية.');
          setDisablePassword('');
          refetch();
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <div className="mx-auto max-w-lg space-y-6">
      <Card>
        <CardHeader
          title="المصادقة الثنائية (2FA)"
          subtitle="طبقة حماية إضافية - هيتطلب كود عبر SMS كل ما تسجّل دخول"
        />
        <div className="p-5">
          {isLoading ? (
            <p className="text-sm text-nile-700/70 dark:text-sand-200/70">جاري التحميل...</p>
          ) : status?.twoFactorEnabled ? (
            <div className="space-y-4">
              <div className="flex items-center gap-2 rounded-xl bg-success-50 px-4 py-3 text-success-700">
                <ShieldCheck className="size-5 shrink-0" />
                <p className="text-sm font-semibold">المصادقة الثنائية مفعّلة على حسابك</p>
              </div>
              <form onSubmit={handleDisable} className="space-y-3">
                <Input
                  label="كلمة المرور"
                  type="password"
                  required
                  placeholder="••••••••"
                  value={disablePassword}
                  onChange={(e) => setDisablePassword(e.target.value)}
                  icon={<Lock />}
                  hint="لازم تأكيد كلمة المرور عشان توقف المصادقة الثنائية"
                />
                <Button
                  type="submit"
                  variant="danger"
                  className="w-full"
                  loading={disableTwoFactor.isPending}
                  icon={<ShieldOff className="size-4" />}
                >
                  إيقاف المصادقة الثنائية
                </Button>
              </form>
            </div>
          ) : !status?.phoneNumberConfirmed ? (
            <p className="text-sm text-nile-700/70 dark:text-sand-200/70">
              لازم توثّق رقم هاتفك الأول قبل ما تقدر تفعّل المصادقة الثنائية.
            </p>
          ) : enableStep === 'idle' ? (
            <div className="space-y-4">
              <p className="text-sm text-nile-700/70 dark:text-sand-200/70">
                لسه مش مفعّلة. لما تفعّلها، هيتطلب منك كود يوصلك عبر SMS كل ما تسجّل دخول.
              </p>
              <Button
                className="w-full"
                loading={enableTwoFactor.isPending}
                onClick={handleStartEnable}
                icon={<ShieldCheck className="size-4" />}
              >
                تفعيل المصادقة الثنائية
              </Button>
            </div>
          ) : (
            <form onSubmit={handleConfirmEnable} className="space-y-4">
              <Input
                label="كود التفعيل"
                required
                inputMode="numeric"
                maxLength={6}
                placeholder="123456"
                value={enableCode}
                onChange={(e) => setEnableCode(e.target.value)}
                hint={`تم إرسال الكود إلى ${maskedPhoneNumber}`}
              />
              <Button
                type="submit"
                className="w-full"
                loading={confirmEnable.isPending}
                icon={<KeyRound className="size-4" />}
              >
                تأكيد التفعيل
              </Button>
            </form>
          )}
        </div>
      </Card>

      <AuthenticatorCard />

      <ActiveSessionsCard />
    </div>
  );
}
