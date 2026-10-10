import { useAnalyticsConsent } from '../../hooks/useAnalyticsConsent';
import { browserOptsOut, isAnalyticsConfigured, setConsent } from '../../lib/analytics';

/** Lets anyone (logged in or not) see and change their analytics choice at any time. Renders nothing when analytics is off. */
export function AnalyticsPreference() {
  const consent = useAnalyticsConsent();

  if (!isAnalyticsConfigured()) return null;

  if (browserOptsOut()) {
    return (
      <p className="rounded-xl bg-sand-100 p-3 text-sm dark:bg-nile-800">
        متصفحك مضبوط على عدم التتبع (Do Not Track)، فلا نقيس استخدامك.
      </p>
    );
  }

  const granted = consent === 'granted';

  return (
    <div className="flex items-center justify-between gap-3 rounded-xl bg-sand-100 p-3 text-sm dark:bg-nile-800">
      <span>قياس الاستخدام المجهول: <strong>{granted ? 'مفعّل' : 'متوقف'}</strong></span>
      <button
        type="button"
        onClick={() => setConsent(granted ? 'denied' : 'granted')}
        className="rounded-lg border border-nile-300 px-3 py-1.5 font-semibold hover:bg-white dark:border-nile-600 dark:hover:bg-nile-900"
      >
        {granted ? 'إيقاف' : 'تفعيل'}
      </button>
    </div>
  );
}
