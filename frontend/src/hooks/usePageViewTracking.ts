import { useEffect } from 'react';
import { useLocation } from 'react-router-dom';
import { scrubPath, track } from '../lib/analytics';
import { useAnalyticsConsent } from './useAnalyticsConsent';

/**
 * One `page_view` per route change, with the scrubbed route pattern only.
 * Re-runs when consent flips to 'granted' so the page the person is on while
 * pressing "agree" is counted; before that (or after a refusal) track() is a no-op.
 */
export function usePageViewTracking() {
  const { pathname } = useLocation();
  const consent = useAnalyticsConsent();

  useEffect(() => {
    if (consent === 'granted') {
      track('page_view', { path: scrubPath(pathname) });
    }
  }, [pathname, consent]);
}
