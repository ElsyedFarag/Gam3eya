import { useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { CheckCircle2, Loader2, XCircle } from 'lucide-react';
import { AuthLayout } from './AuthLayout';
import { useConfirmEmail } from '../../hooks/useAuth';
import { getErrorMessage } from '../../lib/api';

export default function ConfirmEmailPage() {
  const [params] = useSearchParams();
  const confirmEmail = useConfirmEmail();
  const [status, setStatus] = useState<'loading' | 'success' | 'error'>('loading');
  const [errorMessage, setErrorMessage] = useState('');
  const attempted = useRef(false);

  const userId = params.get('userId') ?? '';
  const token = params.get('token') ?? '';

  useEffect(() => {
    if (attempted.current) return;
    attempted.current = true;

    if (!userId || !token) {
      setStatus('error');
      setErrorMessage('الرابط غير مكتمل.');
      return;
    }

    confirmEmail.mutate(
      { userId, token },
      {
        onSuccess: () => setStatus('success'),
        onError: (err) => {
          setStatus('error');
          setErrorMessage(getErrorMessage(err));
        },
      },
    );
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [userId, token]);

  return (
    <AuthLayout title="تأكيد البريد الإلكتروني" subtitle="بنتحقق من رابط التفعيل بتاعك">
      <div className="rounded-2xl border border-nile-100 dark:border-nile-800 p-6 text-center">
        {status === 'loading' && (
          <>
            <Loader2 className="mx-auto size-8 animate-spin text-nile-600" />
            <p className="mt-3 text-sm text-nile-700/70 dark:text-sand-200/70">جاري التأكيد...</p>
          </>
        )}
        {status === 'success' && (
          <>
            <CheckCircle2 className="mx-auto size-8 text-success-600" />
            <p className="mt-3 text-sm font-semibold text-nile-950 dark:text-sand-50">تم تفعيل بريدك الإلكتروني بنجاح</p>
          </>
        )}
        {status === 'error' && (
          <>
            <XCircle className="mx-auto size-8 text-danger-600" />
            <p className="mt-3 text-sm font-semibold text-nile-950 dark:text-sand-50">تعذر التأكيد</p>
            <p className="mt-1 text-sm text-nile-700/70 dark:text-sand-200/70">{errorMessage}</p>
          </>
        )}
      </div>
      <p className="mt-6 text-center text-sm text-nile-700/70 dark:text-sand-200/70">
        <Link to="/login" className="font-semibold text-nile-800 dark:text-sand-100 hover:text-nile-950 dark:hover:text-sand-50">
          الرجوع لتسجيل الدخول
        </Link>
      </p>
    </AuthLayout>
  );
}
