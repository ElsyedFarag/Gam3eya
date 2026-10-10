import { useState } from 'react';
import { Link } from 'react-router-dom';
import toast from 'react-hot-toast';
import { ShieldCheck } from 'lucide-react';
import { useAcceptTerms } from '../../hooks/useAuth';
import { getErrorMessage } from '../../lib/api';
import { Button } from '../ui/Button';

/**
 * Rendered at the app root (see App.tsx) whenever
 * authStore.requiresTermsAcceptance is true - covers both "just logged
 * in and the login response said so" and "already had a session open
 * when CurrentTermsVersion got bumped" (see useTermsStatus in App.tsx).
 * Deliberately has no close/dismiss affordance other than accepting:
 * this exists specifically to gate further use, so an "X" button would
 * defeat the point.
 */
export function TermsGateModal() {
  const [checked, setChecked] = useState(false);
  const acceptTerms = useAcceptTerms();

  async function handleAccept() {
    try {
      await acceptTerms.mutateAsync();
      toast.success('تم تسجيل موافقتك، شكرًا لك.');
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  }

  return (
    <div className="fixed inset-0 z-[100] flex items-center justify-center bg-nile-950/60 p-4">
      <div className="w-full max-w-md rounded-card bg-white p-6 shadow-2xl dark:bg-nile-900">
        <div className="mb-4 flex items-center gap-3">
          <div className="flex size-11 items-center justify-center rounded-xl bg-gold-100 text-gold-600 dark:bg-gold-600/20 dark:text-gold-100">
            <ShieldCheck className="size-5" />
          </div>
          <div>
            <h2 className="font-display text-lg font-bold text-nile-950 dark:text-sand-50">تحديث الشروط والأحكام</h2>
            <p className="text-sm text-nile-700/60 dark:text-sand-200/60">نحتاج موافقتك على النسخة الجديدة للمتابعة</p>
          </div>
        </div>

        <p className="mb-4 text-sm leading-relaxed text-nile-800/90 dark:text-sand-100/90">
          قمنا بتحديث الشروط والأحكام وسياسة الخصوصية الخاصة بالتطبيق. برجاء مراجعتها والموافقة عليها حتى تقدر
          تكمل استخدام "جمعية".
        </p>

        <Link
          to="/terms"
          target="_blank"
          rel="noopener"
          className="mb-4 inline-block text-sm font-semibold text-nile-800 underline hover:text-nile-950 dark:text-sand-100 dark:hover:text-sand-50"
        >
          قراءة الشروط والأحكام كاملة
        </Link>

        <label className="mb-4 flex cursor-pointer items-start gap-2 text-sm text-nile-800 dark:text-sand-100">
          <input
            type="checkbox"
            checked={checked}
            onChange={(e) => setChecked(e.target.checked)}
            className="mt-0.5 size-4 rounded border-nile-200 text-nile-900 focus:ring-nile-400 dark:border-nile-700 dark:bg-nile-800"
          />
          <span>قرأت الشروط والأحكام وسياسة الخصوصية وأوافق عليها</span>
        </label>

        <Button className="w-full" disabled={!checked} loading={acceptTerms.isPending} onClick={handleAccept}>
          أوافق وأكمل
        </Button>
      </div>
    </div>
  );
}
