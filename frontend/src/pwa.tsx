import { registerSW } from 'virtual:pwa-register';
import toast from 'react-hot-toast';

/**
 * Registers the service worker built by vite-plugin-pwa (see
 * vite.config.ts - registerType: 'prompt'). Deliberately does NOT
 * auto-activate a new version in the background: this app moves money,
 * so silently swapping the running app shell for a new one mid-session
 * risks the open tab's JS getting out of sync with what the user is
 * looking at (e.g. a stale "pay" button posting against a contract the
 * server has since changed). Instead, an update sits ready-but-inactive
 * until the person explicitly confirms via this toast.
 *
 * Call once from main.tsx, after the initial render.
 */
export function registerPwa(): void {
  // No-op with an empty service worker file when running from source
  // (`npm run dev`) - vite-plugin-pwa only emits a real one on
  // `npm run build`, so this is safe to call unconditionally.
  const updateSW = registerSW({
    onNeedRefresh() {
      toast(
        (t) => (
          <div className="flex items-center gap-3">
            <span>يتوفر تحديث جديد للتطبيق</span>
            <button
              type="button"
              className="rounded-lg bg-nile-900 px-3 py-1.5 text-xs font-semibold text-white"
              onClick={() => {
                toast.dismiss(t.id);
                updateSW(true);
              }}
            >
              تحديث الآن
            </button>
          </div>
        ),
        { duration: Infinity, id: 'pwa-update' },
      );
    },
    onOfflineReady() {
      toast.success('التطبيق جاهز للعمل بدون اتصال بالإنترنت', { id: 'pwa-offline-ready' });
    },
    onRegisterError(error) {
      // Never surface this to the user - a failed service-worker
      // registration (e.g. an unsupported browser, or dev tools with SW
      // disabled) shouldn't block or alarm anyone using the plain web app.
      console.error('PWA service worker registration failed:', error);
    },
  });

  // public/push-notifications.js's notificationclick handler focuses an
  // already-open tab but can't navigate it directly (a service worker
  // has no access to the page's router) - it posts this message instead,
  // and App.tsx's usePushNavigation listens for it to call React
  // Router's navigate().
  navigator.serviceWorker?.addEventListener?.('message', (event) => {
    if (event.data?.type === 'push-notification-click' && typeof event.data.url === 'string') {
      window.dispatchEvent(new CustomEvent('push-navigate', { detail: event.data.url }));
    }
  });
}
