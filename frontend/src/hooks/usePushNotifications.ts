import { useQuery } from '@tanstack/react-query';
import { api } from '../lib/api';
import type { ApiResponse } from '../lib/types';

/**
 * PushManager.subscribe() wants the VAPID public key as a raw
 * Uint8Array, not the base64url string GetVapidPublicKeyQuery returns -
 * this is the standard conversion (see MDN's Web Push guide).
 */
function urlBase64ToUint8Array(base64String: string): Uint8Array {
  const padding = '='.repeat((4 - (base64String.length % 4)) % 4);
  const base64 = (base64String + padding).replace(/-/g, '+').replace(/_/g, '/');
  const rawData = window.atob(base64);

  const bytes = new Uint8Array(rawData.length);
  for (let i = 0; i < rawData.length; i++) {
    bytes[i] = rawData.charCodeAt(i);
  }
  return bytes;
}

export function isPushSupported(): boolean {
  return 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;
}

export function useVapidPublicKey() {
  return useQuery({
    queryKey: ['notifications', 'push', 'vapid-public-key'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<string>>('/notifications/push/vapid-public-key');
      // react-query treats an undefined result as a bug and warns about it,
      // so normalise a missing/empty key to null - callers already guard on
      // a falsy key before trying to subscribe.
      return data.data ?? null;
    },
    enabled: isPushSupported(),
    staleTime: Infinity, // a server config value, not user data - no reason to ever refetch mid-session
  });
}

/**
 * Requests notification permission (if not already decided) and
 * registers a subscription with both the browser's push service and
 * this API. Returns 'granted' | 'denied' | 'unsupported' rather than
 * throwing for the expected outcomes, since "the user said no" is a
 * normal result here, not an error - callers should only treat an
 * actual thrown exception (a network failure, say) as unexpected.
 */
export async function enablePushNotifications(vapidPublicKey: string): Promise<'granted' | 'denied' | 'unsupported'> {
  if (!isPushSupported()) return 'unsupported';

  const permission = await Notification.requestPermission();
  if (permission !== 'granted') return 'denied';

  const registration = await navigator.serviceWorker.ready;

  let subscription = await registration.pushManager.getSubscription();
  if (!subscription) {
    subscription = await registration.pushManager.subscribe({
      userVisibleOnly: true, // required by Chrome/Firefox: every push must surface a visible notification, no silent background pushes
      // `as BufferSource`: with @types/node installed, TS's global Uint8Array
      // widens to Uint8Array<ArrayBufferLike> (SharedArrayBuffer included),
      // which lib.dom's BufferSource/ArrayBufferView<ArrayBuffer> rejects -
      // a types-only mismatch (this array is always a plain, non-shared
      // ArrayBuffer at runtime; atob/charCodeAt never produce anything
      // else), not a real runtime concern. See
      // microsoft/TypeScript#60082 for the underlying lib conflict.
      applicationServerKey: urlBase64ToUint8Array(vapidPublicKey) as BufferSource,
    });
  }

  const json = subscription.toJSON();
  const p256dh = json.keys?.p256dh;
  const auth = json.keys?.auth;

  if (!p256dh || !auth) {
    throw new Error('Push subscription is missing encryption keys.');
  }

  await api.post('/notifications/push/subscriptions', {
    endpoint: subscription.endpoint,
    p256dh,
    auth,
  });

  return 'granted';
}

/** Unsubscribes both at the browser level and on the server - a partial unsubscribe (only one side) would either leave the API sending to a dead endpoint or the browser silently swallowing pushes the API thinks it's still delivering. */
export async function disablePushNotifications(): Promise<void> {
  if (!isPushSupported()) return;

  const registration = await navigator.serviceWorker.ready;
  const subscription = await registration.pushManager.getSubscription();

  if (!subscription) return;

  const endpoint = subscription.endpoint;
  await subscription.unsubscribe();

  await api.delete('/notifications/push/subscriptions', { params: { endpoint } });
}

/** Whether *this browser* currently has an active push subscription - used to render the toggle's initial state. Not the same as Notification.permission === 'granted', which just means permission was granted at some point, not that a subscription still exists. */
export async function getPushSubscriptionStatus(): Promise<boolean> {
  if (!isPushSupported()) return false;

  const registration = await navigator.serviceWorker.ready;
  const subscription = await registration.pushManager.getSubscription();
  return subscription !== null;
}
