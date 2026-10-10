import { useState } from 'react';
import { Link } from 'react-router-dom';
import { CheckCircle2, Send } from 'lucide-react';
import toast from 'react-hot-toast';
import { AuthLayout } from './AuthLayout';
import { Input } from '../../components/ui/Input';
import { Button } from '../../components/ui/Button';
import { useForgotPassword } from '../../hooks/useAuth';
import { getErrorMessage } from '../../lib/api';

export default function ForgotPasswordPage() {
  const [email, setEmail] = useState('');
  const [sent, setSent] = useState(false);
  const forgotPassword = useForgotPassword();

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    forgotPassword.mutate(
      { email },
      {
        onSuccess: () => setSent(true),
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <AuthLayout title="نسيت كلمة المرور؟" subtitle="اكتب بريدك الإلكتروني وهنبعتلك رابط لإعادة التعيين">
      {sent ? (
        <div className="rounded-2xl border border-success-100 bg-success-100/40 p-5 text-center dark:border-success-600/30 dark:bg-success-600/10">
          <CheckCircle2 className="mx-auto size-8 text-success-600" />
          <p className="mt-3 text-sm font-semibold text-nile-950 dark:text-sand-50">اتبعت لو كان الإيميل مسجل عندنا</p>
          <p className="mt-1 text-sm text-nile-700/70 dark:text-sand-200/70">راجع بريدك الإلكتروني عشان تكمل تعيين كلمة المرور الجديدة.</p>
        </div>
      ) : (
        <form onSubmit={handleSubmit} className="space-y-4">
          <Input
            label="البريد الإلكتروني"
            type="email"
            required
            value={email}
            onChange={(e) => setEmail(e.target.value)}
          />
          <Button type="submit" className="w-full" loading={forgotPassword.isPending} icon={<Send className="size-4" />}>
            إرسال رابط إعادة التعيين
          </Button>
        </form>
      )}
      <p className="mt-6 text-center text-sm text-nile-700/70 dark:text-sand-200/70">
        رجعت فاكر كلمة المرور؟{' '}
        <Link to="/login" className="font-semibold text-nile-800 dark:text-sand-100 hover:text-nile-950 dark:hover:text-sand-50">
          تسجيل الدخول
        </Link>
      </p>
    </AuthLayout>
  );
}
