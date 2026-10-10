import { useEffect, useState } from 'react';
import QRCode from 'qrcode';
import toast from 'react-hot-toast';
import { Copy, KeyRound, Lock, RefreshCw, Smartphone } from 'lucide-react';
import { Card, CardHeader } from '../ui/Card';
import { Input } from '../ui/Input';
import { Button } from '../ui/Button';
import {
  getErrorMessage,
  useConfirmAuthenticator,
  useRegenerateRecoveryCodes,
  useSetupAuthenticator,
  useTwoFactorStatus,
} from '../../hooks/useAuth';
import type { SetupAuthenticatorResult } from '../../lib/types';

type Step = 'idle' | 'password' | 'scan';

function RecoveryCodesPanel({ codes, onDone }: { codes: string[]; onDone: () => void }) {
  const text = codes.join('\n');

  async function copy() {
    try {
      await navigator.clipboard.writeText(text);
      toast.success('تم نسخ الأكواد');
    } catch {
      toast.error('تعذر النسخ - انسخها يدويًا');
    }
  }

  function download() {
    const url = URL.createObjectURL(new Blob([text], { type: 'text/plain' }));
    const a = document.createElement('a');
    a.href = url;
    a.download = 'gam3eya-recovery-codes.txt';
    a.click();
    URL.revokeObjectURL(url);
  }

  return (
    <div className="space-y-3">
      <p className="text-sm font-semibold text-danger-600">
        احفظ الأكواد دي دلوقتي - مش هتظهر تاني. كل كود يُستخدم مرة واحدة لو فقدت هاتفك.
      </p>
      <ul className="grid grid-cols-2 gap-2 rounded-xl bg-nile-50 p-3 font-mono text-sm dark:bg-nile-800" dir="ltr">
        {codes.map((c) => (
          <li key={c}>{c}</li>
        ))}
      </ul>
      <div className="flex gap-2">
        <Button variant="outline" size="sm" onClick={copy} icon={<Copy className="size-4" />}>
          نسخ
        </Button>
        <Button variant="outline" size="sm" onClick={download}>
          تحميل ملف
        </Button>
      </div>
      <Button className="w-full" onClick={onDone}>
        حفظتها
      </Button>
    </div>
  );
}

export default function AuthenticatorCard() {
  const { data: status, isLoading, refetch } = useTwoFactorStatus();
  const setup = useSetupAuthenticator();
  const confirm = useConfirmAuthenticator();
  const regenerate = useRegenerateRecoveryCodes();

  const [step, setStep] = useState<Step>('idle');
  const [password, setPassword] = useState('');
  const [setupData, setSetupData] = useState<SetupAuthenticatorResult | null>(null);
  const [qrDataUrl, setQrDataUrl] = useState<string | null>(null);
  const [code, setCode] = useState('');
  const [shownCodes, setShownCodes] = useState<string[] | null>(null);
  const [regenPassword, setRegenPassword] = useState('');
  const [showRegen, setShowRegen] = useState(false);

  useEffect(() => {
    if (!setupData) return;
    let cancelled = false;
    QRCode.toDataURL(setupData.otpAuthUri, { margin: 1, width: 200 })
      .then((url) => !cancelled && setQrDataUrl(url))
      .catch(() => !cancelled && setQrDataUrl(null));
    return () => {
      cancelled = true;
    };
  }, [setupData]);

  function reset() {
    setStep('idle');
    setPassword('');
    setSetupData(null);
    setQrDataUrl(null);
    setCode('');
  }

  function handleSetup(e: React.FormEvent) {
    e.preventDefault();
    setup.mutate(
      { password },
      {
        onSuccess: (data) => {
          setSetupData(data);
          setPassword('');
          setStep('scan');
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  function handleConfirm(e: React.FormEvent) {
    e.preventDefault();
    confirm.mutate(
      { code: code.trim() },
      {
        onSuccess: (result) => {
          toast.success('تم تفعيل تطبيق المصادقة');
          setShownCodes(result.recoveryCodes);
          reset();
          refetch();
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  function handleRegenerate(e: React.FormEvent) {
    e.preventDefault();
    regenerate.mutate(
      { password: regenPassword },
      {
        onSuccess: (result) => {
          setShownCodes(result.recoveryCodes);
          setRegenPassword('');
          setShowRegen(false);
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <Card>
      <CardHeader
        title="تطبيق المصادقة (Authenticator)"
        subtitle="أأمن من الـ SMS - الكود بيتولّد على هاتفك ومبيتبعتش لأي حد"
      />
      <div className="p-5">
        {isLoading ? (
          <p className="text-sm text-nile-700/70 dark:text-sand-200/70">جاري التحميل...</p>
        ) : shownCodes ? (
          <RecoveryCodesPanel codes={shownCodes} onDone={() => setShownCodes(null)} />
        ) : status?.authenticatorEnabled ? (
          <div className="space-y-4">
            <div className="flex items-center gap-2 rounded-xl bg-success-50 px-4 py-3 text-success-700">
              <Smartphone className="size-5 shrink-0" />
              <p className="text-sm font-semibold">
                تطبيق المصادقة مفعّل · أكواد الاسترداد المتبقية: {status.recoveryCodesLeft}
              </p>
            </div>
            {showRegen ? (
              <form onSubmit={handleRegenerate} className="space-y-3">
                <Input
                  label="كلمة المرور"
                  type="password"
                  required
                  value={regenPassword}
                  onChange={(e) => setRegenPassword(e.target.value)}
                  icon={<Lock />}
                  hint="الأكواد القديمة هتبطل تشتغل"
                />
                <Button type="submit" className="w-full" loading={regenerate.isPending}>
                  إنشاء أكواد جديدة
                </Button>
              </form>
            ) : (
              <Button
                variant="outline"
                className="w-full"
                onClick={() => setShowRegen(true)}
                icon={<RefreshCw className="size-4" />}
              >
                إنشاء أكواد استرداد جديدة
              </Button>
            )}
            <p className="text-xs text-nile-700/70 dark:text-sand-200/70">
              لإيقافه استخدم "إيقاف المصادقة الثنائية" في الكارت اللي فوق.
            </p>
          </div>
        ) : step === 'idle' ? (
          <Button
            className="w-full"
            onClick={() => setStep('password')}
            icon={<Smartphone className="size-4" />}
          >
            {status?.twoFactorEnabled ? 'التحويل لتطبيق المصادقة' : 'تفعيل تطبيق المصادقة'}
          </Button>
        ) : step === 'password' ? (
          <form onSubmit={handleSetup} className="space-y-3">
            <Input
              label="كلمة المرور"
              type="password"
              required
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              icon={<Lock />}
              hint="لتأكيد إنك صاحب الحساب قبل إنشاء المفتاح"
            />
            <div className="flex gap-2">
              <Button type="submit" className="flex-1" loading={setup.isPending}>
                متابعة
              </Button>
              <Button type="button" variant="ghost" onClick={reset}>
                إلغاء
              </Button>
            </div>
          </form>
        ) : (
          <form onSubmit={handleConfirm} className="space-y-4">
            <p className="text-sm">
              1) افتح Google Authenticator أو Microsoft Authenticator أو Authy وامسح الكود.
            </p>
            {qrDataUrl && (
              <img
                src={qrDataUrl}
                alt="QR code لتطبيق المصادقة"
                className="mx-auto size-48 rounded-xl bg-white p-2"
              />
            )}
            <p className="text-center text-xs text-nile-700/70 dark:text-sand-200/70">
              أو أدخل المفتاح يدويًا:
            </p>
            <p
              className="select-all break-all rounded-lg bg-nile-50 px-3 py-2 text-center font-mono text-sm dark:bg-nile-800"
              dir="ltr"
            >
              {setupData?.sharedKey}
            </p>
            <p className="text-sm">2) أدخل الكود المكوّن من 6 أرقام اللي ظهر في التطبيق:</p>
            <Input
              label="كود التحقق"
              required
              inputMode="numeric"
              autoComplete="one-time-code"
              maxLength={7}
              placeholder="123456"
              value={code}
              onChange={(e) => setCode(e.target.value)}
            />
            <div className="flex gap-2">
              <Button
                type="submit"
                className="flex-1"
                loading={confirm.isPending}
                icon={<KeyRound className="size-4" />}
              >
                تأكيد التفعيل
              </Button>
              <Button type="button" variant="ghost" onClick={reset}>
                إلغاء
              </Button>
            </div>
          </form>
        )}
      </div>
    </Card>
  );
}
