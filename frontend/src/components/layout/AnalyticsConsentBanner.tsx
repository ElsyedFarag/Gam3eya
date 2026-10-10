import { Link } from 'react-router-dom';
import { useAnalyticsConsent } from '../../hooks/useAnalyticsConsent';
import { isAnalyticsConfigured, setConsent } from '../../lib/analytics';

/**
 * Asks once, only when analytics is configured for this deployment and the
 * person hasn't decided. "Refuse" is as prominent as "agree" and just as
 * easy - no dark patterns, and the app works identically either way.
 */
export function AnalyticsConsentBanner() {
  const consent = useAnalyticsConsent();

  if (!isAnalyticsConfigured() || consent !== undefined) return null;

  return (
    <div
      role="dialog"
      aria-label="موافقة على قياس الاستخدام"
      dir="rtl"
      className="fixed inset-x-3 bottom-3 z-50 mx-auto max-w-xl rounded-2xl border border-nile-100 bg-white p-4 shadow-xl dark:border-nile-800 dark:bg-nile-900"
    >
      <p className="text-sm leading-relaxed text-nile-800 dark:text-sand-100">
        نستخدم أداة قياس مجهولة الهوية لنعرف أي صفحات بتتستخدم وبنحسّن التطبيق. مش بنرسل اسمك ولا بريدك ولا هاتفك ولا أي مبالغ، والمعرّف عشوائي
        ومش مربوط بحسابك. التطبيق بيشتغل بنفس الشكل سواء وافقت أو لأ.{' '}
        <Link to="/terms" className="font-semibold underline">
          التفاصيل في سياسة الخصوصية
        </Link>
      </p>
      <div className="mt-3 flex gap-2">
        <button
          type="button"
          onClick={() => setConsent('granted')}
          className="flex-1 rounded-xl bg-nile-900 px-4 py-2 text-sm font-semibold text-sand-50 hover:bg-nile-800"
        >
          موافق
        </button>
        <button
          type="button"
          onClick={() => setConsent('denied')}
          className="flex-1 rounded-xl border border-nile-200 px-4 py-2 text-sm font-semibold text-nile-900 hover:bg-nile-50 dark:border-nile-700 dark:text-sand-50 dark:hover:bg-nile-800"
        >
          لأ، شكرًا
        </button>
      </div>
    </div>
  );
}
