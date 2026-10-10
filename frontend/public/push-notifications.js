/* eslint-env serviceworker */
/* global self */

/**
 * Loaded via `importScripts('/push-notifications.js')` from the
 * Workbox-generated service worker (see vite.config.ts's `workbox`
 * config) - NOT written as its own custom service worker, and not
 * bundled/type-checked by Vite (it's served as-is from public/). A
 * separate `strategy: 'injectManifest'` custom service worker would let
 * this be a real TypeScript module instead, at the cost of a build
 * pipeline change (workbox-precaching as a real dependency, hand-written
 * precache/offline logic replacing what `workbox: {...}` currently does
 * automatically) - not worth that for two event listeners.
 *
 * Plain vanilla JS, no imports, no bundler - this file must run
 * correctly exactly as written on disk.
 */

self.addEventListener('push', (event) => {
  if (!event.data) return;

  let payload;
  try {
    payload = event.data.json();
  } catch {
    // Not valid JSON - still show *something* rather than silently
    // drop a notification the server clearly intended the user to see.
    payload = { title: 'جمعية', body: event.data.text() };
  }

  const title = payload.title || 'جمعية';
  const options = {
    body: payload.body || '',
    icon: '/icon-192.png',
    badge: '/icon-192.png',
    dir: 'rtl',
    lang: 'ar',
    // Carried through to the notificationclick handler below - this is
    // how "which in-app page should opening this notification go to"
    // survives from PushNotificationOutbox.Url on the server to a
    // browser tab getting focused/opened.
    data: { url: payload.url || '/' },
  };

  event.waitUntil(self.registration.showNotification(title, options));
});

self.addEventListener('notificationclick', (event) => {
  event.notification.close();

  const targetUrl = event.notification.data && event.notification.data.url
    ? event.notification.data.url
    : '/';

  event.waitUntil(
    self.clients
      .matchAll({ type: 'window', includeUncontrolled: true })
      .then((clientsList) => {
        // Prefer focusing a tab that's already open (even on a
        // different page of the app) over opening a new one - a user
        // who already has the app open shouldn't end up with two tabs
        // of it just because a notification arrived.
        for (const client of clientsList) {
          if ('focus' in client) {
            client.postMessage({ type: 'push-notification-click', url: targetUrl });
            return client.focus();
          }
        }

        if (self.clients.openWindow) {
          return self.clients.openWindow(targetUrl);
        }

        return undefined;
      }),
  );
});
