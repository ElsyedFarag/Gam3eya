import axios, { AxiosError, type InternalAxiosRequestConfig } from 'axios';
import type { ApiResponse, RefreshTokenResult } from './types';

// Strips any trailing slash(es) so every place that appends a path with its
// own leading "/" (e.g. `${API_BASE_URL}/auth/refresh-token`) can't produce
// a doubled "//" - VITE_API_BASE_URL is documented (and set in .env/.env.example)
// with a trailing slash, and a doubled slash in the path doesn't match any
// ASP.NET Core route, so a request built that way 404s outright (this broke
// the refresh-token call specifically, since it uses a bare axios.post with
// a manually-built URL below instead of the `api` instance's own baseURL).
const RAW_API_BASE_URL = import.meta.env.VITE_API_BASE_URL ?? 'https://localhost:7165/api/v1';
export const API_BASE_URL = RAW_API_BASE_URL.replace(/\/+$/, '');

// The API's own origin, without the trailing "/api" - static assets like
// uploaded avatars are served by ASP.NET's UseStaticFiles() straight off
// wwwroot, not under the /api prefix that every JSON endpoint uses.
export const API_ORIGIN = API_BASE_URL.replace(/\/api(?:\/v\d+)?\/?$/, '');

/**
 * Turns a relative asset path returned by the backend (e.g. a user's
 * `profilePictureUrl`, like "/uploads/avatars/xxx.jpg") into an absolute
 * URL an <img> tag can load. Returns null through untouched so callers
 * can keep using their existing "no picture" fallback.
 */
export function getAssetUrl(relativePath: string | null | undefined): string | null {
  if (!relativePath) return null;
  if (/^https?:\/\//i.test(relativePath)) return relativePath;
  return `${API_ORIGIN}${relativePath.startsWith('/') ? '' : '/'}${relativePath}`;
}

const ACCESS_TOKEN_KEY = 'gam3eya.accessToken';
const REFRESH_TOKEN_KEY = 'gam3eya.refreshToken';

export const tokenStorage = {
  getAccessToken: () => localStorage.getItem(ACCESS_TOKEN_KEY),
  getRefreshToken: () => localStorage.getItem(REFRESH_TOKEN_KEY),
  setTokens: (accessToken: string, refreshToken: string) => {
    localStorage.setItem(ACCESS_TOKEN_KEY, accessToken);
    localStorage.setItem(REFRESH_TOKEN_KEY, refreshToken);
  },
  clear: () => {
    localStorage.removeItem(ACCESS_TOKEN_KEY);
    localStorage.removeItem(REFRESH_TOKEN_KEY);
  },
};

// No global Content-Type here on purpose: axios already sets
// "application/json" by itself for a plain-object body, and a hardcoded
// default would also be applied to FormData uploads (KYC documents, the
// profile avatar) - which then go out as JSON with no multipart
// boundary, and ASP.NET rejects them with 415 before the action that
// binds IFormFile is ever reached. The request interceptor below strips
// the header for FormData so the browser can set it (with the boundary)
// itself, in case a caller ever passes one explicitly.
export const api = axios.create({
  baseURL: API_BASE_URL,
});

/**
 * Header config for an endpoint decorated with [Idempotent] on the backend
 * (payment/payout create-pay-reverse-cancel actions). Pass the SAME key
 * for every retry of one logical user action (a network retry, or a
 * rapid double-click before a button's disabled state kicks in) so the
 * server replays the original result instead of double-charging/
 * double-paying - then generate a genuinely new key only when the person
 * starts a distinct new action (e.g. reopening a "record payment" modal
 * to record a *different* payment). See useIdempotencyKey in
 * hooks/usePayments.ts for the React-side half of this: a key that's
 * stable for exactly as long as it should be, tied to a modal's
 * open/target state rather than either "once per render" (would replay
 * unrelated later actions) or "once per keystroke" (wouldn't protect
 * against a double-click at all). Omitting `key` here falls back to a
 * fresh random one - only appropriate for a one-off call with no
 * meaningful retry path of its own.
 */
export function idempotencyHeaders(key?: string) {
  return { 'Idempotency-Key': key ?? crypto.randomUUID() };
}

api.interceptors.request.use((config) => {
  const token = tokenStorage.getAccessToken();
  if (token && config.headers) {
    config.headers.Authorization = `Bearer ${token}`;
  }
  // Multipart uploads must carry the browser-generated boundary, which
  // only happens if nothing has pinned Content-Type to something else.
  if (config.data instanceof FormData && config.headers) {
    delete config.headers['Content-Type'];
  }
  return config;
});

let isRefreshing = false;
let refreshQueue: Array<(token: string | null) => void> = [];

function resolveQueue(token: string | null) {
  refreshQueue.forEach((cb) => cb(token));
  refreshQueue = [];
}

// Fired when a refresh attempt fails outright, so the app shell can
// redirect to /login and clear in-memory auth state.
export let onAuthExpired: () => void = () => {};
export function setOnAuthExpired(fn: () => void) {
  onAuthExpired = fn;
}

api.interceptors.response.use(
  (response) => response,
  async (error: AxiosError<ApiResponse<unknown>>) => {
    const originalRequest = error.config as (InternalAxiosRequestConfig & { _retry?: boolean }) | undefined;

    const isAuthRoute =
      originalRequest?.url?.includes('/auth/login') ||
      originalRequest?.url?.includes('/auth/register') ||
      originalRequest?.url?.includes('/auth/refresh-token');

    if (error.response?.status === 401 && originalRequest && !originalRequest._retry && !isAuthRoute) {
      const accessToken = tokenStorage.getAccessToken();
      const refreshToken = tokenStorage.getRefreshToken();

      if (!accessToken || !refreshToken) {
        onAuthExpired();
        return Promise.reject(error);
      }

      if (isRefreshing) {
        return new Promise((resolve, reject) => {
          refreshQueue.push((newToken) => {
            if (newToken && originalRequest.headers) {
              originalRequest.headers.Authorization = `Bearer ${newToken}`;
              originalRequest._retry = true;
              resolve(api(originalRequest));
            } else {
              reject(error);
            }
          });
        });
      }

      isRefreshing = true;
      try {
        const response = await axios.post<ApiResponse<RefreshTokenResult>>(
          `${API_BASE_URL}/auth/refresh-token`,
          { accessToken, refreshToken },
        );
        const result = response.data.data;
        tokenStorage.setTokens(result.accessToken, result.refreshToken);
        isRefreshing = false;
        resolveQueue(result.accessToken);

        originalRequest._retry = true;
        if (originalRequest.headers) {
          originalRequest.headers.Authorization = `Bearer ${result.accessToken}`;
        }
        return api(originalRequest);
      } catch (refreshError) {
        isRefreshing = false;
        resolveQueue(null);
        tokenStorage.clear();
        onAuthExpired();
        return Promise.reject(refreshError);
      }
    }

    return Promise.reject(error);
  },
);

/** Extracts a human-readable message out of an Axios/API error. */
export function getErrorMessage(error: unknown): string {
  if (axios.isAxiosError(error)) {
    const apiError = error as AxiosError<ApiResponse<unknown>>;
    const data = apiError.response?.data;
    if (data?.errors && data.errors.length > 0) {
      return data.errors.join(' - ');
    }
    if (data?.message) {
      return data.message;
    }
    if (apiError.message === 'Network Error') {
      return 'تعذر الاتصال بالسيرفر. اتأكد إن الباك اند شغال والدومين مسموح به في CORS.';
    }
    return apiError.message;
  }
  if (error instanceof Error) return error.message;
  return 'حصل خطأ غير متوقع.';
}
