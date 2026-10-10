/**
 * Product analytics (Mixpanel) - strictly opt-in, twice over:
 *
 *  1. Deployment opt-in: with no VITE_MIXPANEL_TOKEN nothing in this file does
 *     anything - no banner, no storage, no network. Local dev and any
 *     deployment that hasn't set the token behave exactly as before.
 *  2. User opt-in: even with a token, nothing is stored or sent until the
 *     person presses "agree" on the consent banner. Browsers that send
 *     Do-Not-Track / Global-Privacy-Control are treated as having declined
 *     and are never asked. Declining (or withdrawing later) deletes the
 *     anonymous id.
 *
 * Privacy rules, because this is a financial app (same spirit as monitoring.ts):
 *  - the id is a random UUID that is NOT linked to the account - no user id,
 *    email, phone or name is ever sent, and callers must not put any in props;
 *  - only the route PATTERN is sent (/groups/:id, never the actual id) and
 *    never a query string or hash (they carry one-time reset/confirm tokens);
 *  - `ip=0` stops Mixpanel from geolocating the request;
 *  - no cookies, no session replay, no autocapture of clicks or form fields.
 *
 * Sent with plain fetch (form-encoded `data=<base64 json>`, the same wire
 * format Mixpanel's own browser SDK uses) instead of the npm SDK, so there's
 * no new dependency, the bundle doesn't grow, and script-src can stay 'self'.
 * The only CSP change needed is connect-src (ANALYTICS_ORIGIN in nginx).
 */

const TOKEN = import.meta.env.VITE_MIXPANEL_TOKEN as string | undefined;
const API_HOST = (
  (import.meta.env.VITE_MIXPANEL_API_HOST as string | undefined) || 'https://api.mixpanel.com'
).replace(/\/+$/, '');

const CONSENT_KEY = 'gam3eya.analytics-consent';
const ID_KEY = 'gam3eya.analytics-id';
const CONSENT_EVENT = 'gam3eya:analytics-consent';

export type AnalyticsConsent = 'granted' | 'denied';
export type AnalyticsProps = Record<string, string | number | boolean>;

export function isAnalyticsConfigured(): boolean {
  return Boolean(TOKEN);
}

/** True when the browser itself says "don't track me" - that always wins over a stored choice. */
export function browserOptsOut(): boolean {
  if (typeof navigator === 'undefined') return false;
  const nav = navigator as Navigator & { globalPrivacyControl?: boolean };
  return nav.doNotTrack === '1' || nav.globalPrivacyControl === true;
}

function readStorage(key: string): string | null {
  try {
    return localStorage.getItem(key);
  } catch {
    return null; // private mode / storage blocked: behave as "no stored value"
  }
}

function writeStorage(key: string, value: string | null) {
  try {
    if (value === null) localStorage.removeItem(key);
    else localStorage.setItem(key, value);
  } catch {
    // Storage unavailable: the choice just won't persist, which fails safe
    // (nothing is tracked without a readable 'granted').
  }
}

/** undefined = the person hasn't decided yet. */
export function getConsent(): AnalyticsConsent | undefined {
  if (!TOKEN) return 'denied';
  if (browserOptsOut()) return 'denied';
  const stored = readStorage(CONSENT_KEY);
  return stored === 'granted' || stored === 'denied' ? stored : undefined;
}

export function setConsent(consent: AnalyticsConsent) {
  writeStorage(CONSENT_KEY, consent);
  if (consent === 'denied') writeStorage(ID_KEY, null);
  window.dispatchEvent(new Event(CONSENT_EVENT));
}

/** For useSyncExternalStore: fires on this tab's changes and on other tabs' (storage event). */
export function subscribeConsent(callback: () => void): () => void {
  window.addEventListener(CONSENT_EVENT, callback);
  window.addEventListener('storage', callback);
  return () => {
    window.removeEventListener(CONSENT_EVENT, callback);
    window.removeEventListener('storage', callback);
  };
}

function uuid(): string {
  return typeof crypto !== 'undefined' && 'randomUUID' in crypto
    ? crypto.randomUUID()
    : `${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}`;
}

/** Created lazily, i.e. only after consent, and deleted again when consent is withdrawn. */
function getAnonymousId(): string {
  const existing = readStorage(ID_KEY);
  if (existing) return existing;
  const id = uuid();
  writeStorage(ID_KEY, id);
  return id;
}

const UUID_SEGMENT = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** "/groups/3f2a...-...?x=1" -> "/groups/:id": drops ids, query string and hash. */
export function scrubPath(pathname: string): string {
  return (
    pathname
      .split(/[?#]/)[0]
      .split('/')
      .map((segment) => (UUID_SEGMENT.test(segment) || /^\d+$/.test(segment) ? ':id' : segment))
      .join('/') || '/'
  );
}

/**
 * Fire-and-forget. Does nothing unless configured AND consent is 'granted'.
 * Never throws and never blocks the UI. `props` must be non-identifying and
 * plain ASCII (btoa below); caller-supplied keys can't override token/id.
 */
export function track(event: string, props: AnalyticsProps = {}): void {
  if (!TOKEN || getConsent() !== 'granted') return;

  try {
    const payload = [
      {
        event,
        properties: {
          ...props,
          token: TOKEN,
          distinct_id: getAnonymousId(),
          time: Math.floor(Date.now() / 1000),
          $insert_id: uuid(),
        },
      },
    ];

    void fetch(`${API_HOST}/track?ip=0`, {
      method: 'POST',
      body: new URLSearchParams({ data: btoa(JSON.stringify(payload)) }),
      // We never read the reply, and no-cors keeps this a "simple" request (no preflight).
      mode: 'no-cors',
      credentials: 'omit',
      keepalive: true,
    }).catch(() => {
      /* analytics must never surface an error to the person */
    });
  } catch {
    /* e.g. btoa on a non-Latin1 prop: drop the event, never break the app */
  }
}
