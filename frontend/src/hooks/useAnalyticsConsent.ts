import { useSyncExternalStore } from 'react';
import { getConsent, subscribeConsent, type AnalyticsConsent } from '../lib/analytics';

/** Current analytics choice; `undefined` while the person hasn't decided yet. */
export function useAnalyticsConsent(): AnalyticsConsent | undefined {
  return useSyncExternalStore(subscribeConsent, getConsent, () => undefined);
}
