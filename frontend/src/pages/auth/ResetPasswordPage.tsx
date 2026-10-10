import { useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import toast from 'react-hot-toast';
import { KeyRound } from 'lucide-react';
import { AuthLayout } from './AuthLayout';
import { Input } from '../../components/ui/Input';
import { Button } from '../../components/ui/Button';
import { useResetPassword } from '../../hooks/useAuth';
import { getErrorMessage } from '../../lib/api';

export default function ResetPasswordPage() {
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const resetPassword = useResetPassword();
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');

  const userId = params.get('userId') ?? '';
  const token = params.get('token') ?? '';
  const missingParams = !userId || !token;

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (newPassword !== confirmPassword) {
      toast.error('كلمتا المرور مش متطابقتين');
      return;
    }
    resetPassword.mutate(
      { userId, token, newPassword, confirmPassword },
      {
        onSuccess: () => {
          toast.success('تم تغيير كلمة المرور، سجّل دخولك الآن');
          navigate('/login', { replace: true });
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <AuthLayout title="تعيين كلمة مرور جديدة" subtitle="اختار كلمة مرور قوية لحسابك">
      {missingParams ? (
        <div className="rounded-2xl border border-warning-100 bg-warning-100/40 p-5 text-center text-sm text-nile-900 dark:text-sand-100">
          الرابط ده غير صالح أو ناقص بيانات. جرّب تطلب رابط إعادة تعيين جديد.
        </div>
      ) : (
        <form onSubmit={handleSubmit} className="space-y-4">
          <Input
            label="كلمة المرور الجديدة"
            type="password"
            required
            value={newPassword}
            onChange={(e) => setNewPassword(e.target.value)}
          />
          <Input
            label="تأكيد كلمة المرور"
            type="password"
            required
            value={confirmPassword}
            onChange={(e) => setConfirmPassword(e.target.value)}
          />
          <Button type="submit" className="w-full" loading={resetPassword.isPending} icon={<KeyRound className="size-4" />}>
            حفظ كلمة المرور
          </Button>
        </form>
      )}
      <p className="mt-6 text-center text-sm text-nile-700/70 dark:text-sand-200/70">
        <Link to="/login" className="font-semibold text-nile-800 dark:text-sand-100 hover:text-nile-950 dark:hover:text-sand-50">
          الرجوع لتسجيل الدخول
        </Link>
      </p>
    </AuthLayout>
  );
}
