import { captureClientException } from './monitoring';

/**
 * The one place client-side errors go: always logged to the console, and
 * also sent to Sentry when it is enabled (see lib/monitoring.ts - opt-in via
 * VITE_SENTRY_DSN).
 *
 * Privacy: only the error and React's component stack are passed on - never
 * request bodies, tokens or form values.
 */
export function reportClientError(error: unknown, context?: { componentStack?: string | null; source?: string }) {
  console.error(`[client-error]${context?.source ? ` (${context.source})` : ''}`, error, context?.componentStack ?? '');
  captureClientException(error, {
    source: context?.source,
    componentStack: context?.componentStack ?? undefined,
  });
}

let registered = false;

/**
 * Error boundaries only catch errors thrown while React renders. Errors in
 * event handlers, timers and un-awaited promises never reach one, so they are
 * at least reported here (there's no UI to render for them).
 */
export function registerGlobalErrorHandlers() {
  if (registered) return;
  registered = true;

  window.addEventListener('error', (event) => {
    reportClientError(event.error ?? event.message, { source: 'window.onerror' });
  });

  window.addEventListener('unhandledrejection', (event) => {
    reportClientError(event.reason, { source: 'unhandledrejection' });
  });
}

/** True for the "new deployment, old cached bundle" failures - the fix is a reload, not a retry. */
export function isStaleBundleError(error: unknown): boolean {
  const message = error instanceof Error ? error.message : String(error ?? '');
  return /dynamically imported module|Loading chunk|Importing a module script failed|error loading dynamically/i.test(message);
}
