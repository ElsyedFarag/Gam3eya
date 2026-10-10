import * as Sentry from '@sentry/react';

/**
 * Browser error monitoring (Sentry). Entirely opt-in: with no
 * VITE_SENTRY_DSN the SDK is never initialised and nothing leaves the
 * browser - local dev and any deployment that hasn't set it behave exactly as
 * before (errors only go to the console via lib/errorReporting.ts).
 *
 * Privacy rules, because this is a financial app:
 *  - no user identity is ever set, and request cookies/headers/body are
 *    stripped in beforeSend (the SDK's PII defaults are left off);
 *  - no session replay, no performance tracing - errors only;
 *  - every URL that ends up in an event or breadcrumb has its query string
 *    and hash removed, since password-reset / email-confirmation links carry
 *    one-time tokens there (?userId=...&token=...).
 */

let enabled = false;

export function isMonitoringEnabled(): boolean {
  return enabled;
}

/** Drops ?query and #hash; leaves anything that isn't a parseable URL untouched. */
export function scrubUrl(url: string | undefined): string | undefined {
  if (!url) return url;
  try {
    const parsed = new URL(url, window.location.origin);
    return `${parsed.origin}${parsed.pathname}`;
  } catch {
    return url.split(/[?#]/)[0];
  }
}

export function initMonitoring() {
  const dsn = import.meta.env.VITE_SENTRY_DSN as string | undefined;
  if (!dsn || enabled) return;

  Sentry.init({
    dsn,
    environment: import.meta.env.MODE,
    release: (import.meta.env.VITE_APP_RELEASE as string | undefined) || undefined,
    tracesSampleRate: 0,
    // A new deployment while a tab is open makes lazy chunks 404 - the app
    // already handles that with a reload (isStaleBundleError), so it is noise
    // here, not a bug to alert on.
    ignoreErrors: [
      /dynamically imported module/i,
      /Loading chunk .* failed/i,
      /Importing a module script failed/i,
      /ResizeObserver loop/i,
    ],
    beforeSend(event) {
      if (event.request) {
        event.request.url = scrubUrl(event.request.url);
        delete event.request.query_string;
        delete event.request.cookies;
        delete event.request.headers;
        delete event.request.data;
      }
      return event;
    },
    beforeBreadcrumb(breadcrumb) {
      const data = breadcrumb.data;
      if (data) {
        for (const key of ['url', 'from', 'to'] as const) {
          if (typeof data[key] === 'string') data[key] = scrubUrl(data[key] as string);
        }
      }
      // Console breadcrumbs can echo arbitrary values (form fields, tokens).
      if (breadcrumb.category === 'console') return null;
      return breadcrumb;
    },
  });

  enabled = true;
}

/** No-op unless monitoring is enabled. */
export function captureClientException(error: unknown, extra?: Record<string, unknown>) {
  if (!enabled) return;
  Sentry.captureException(error, extra ? { extra } : undefined);
}
