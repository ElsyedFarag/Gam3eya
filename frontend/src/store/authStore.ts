import { create } from 'zustand';
import { tokenStorage } from '../lib/api';
import type { AppRole, AuthUser } from '../lib/types';
import { hasStaffRole } from '../lib/permissions';

const USER_KEY = 'gam3eya.user';

interface AuthState {
  user: AuthUser | null;
  isAuthenticated: boolean;
  // Separate from AuthUser on purpose: this is a transient "there's an
  // action pending" flag re-derived on every login/terms-status check,
  // not a durable profile attribute worth persisting to localStorage the
  // way `user` is - a stale cached "true" surviving a page reload would
  // needlessly re-show the prompt to someone who already accepted.
  requiresTermsAcceptance: boolean;
  setSession: (user: AuthUser, accessToken: string, refreshToken: string, requiresTermsAcceptance?: boolean) => void;
  setRequiresTermsAcceptance: (value: boolean) => void;
  clearSession: () => void;
  hasRole: (...roles: AppRole[]) => boolean;
  isGlobalAdmin: () => boolean;
  /** Holds any back-office role (Admin, Finance, Support, ...). What each may open comes from useStaffAccess. */
  isStaff: () => boolean;
  markPhoneVerified: () => void;
  updateSessionUser: (patch: Partial<AuthUser>) => void;
}

function loadUser(): AuthUser | null {
  const raw = localStorage.getItem(USER_KEY);
  if (!raw) return null;
  try {
    return JSON.parse(raw) as AuthUser;
  } catch {
    return null;
  }
}

export const useAuthStore = create<AuthState>((set, get) => ({
  user: loadUser(),
  isAuthenticated: !!tokenStorage.getAccessToken() && !!loadUser(),
  requiresTermsAcceptance: false,
  setSession: (user, accessToken, refreshToken, requiresTermsAcceptance = false) => {
    tokenStorage.setTokens(accessToken, refreshToken);
    localStorage.setItem(USER_KEY, JSON.stringify(user));
    set({ user, isAuthenticated: true, requiresTermsAcceptance });
  },
  setRequiresTermsAcceptance: (value) => set({ requiresTermsAcceptance: value }),
  clearSession: () => {
    tokenStorage.clear();
    localStorage.removeItem(USER_KEY);
    set({ user: null, isAuthenticated: false, requiresTermsAcceptance: false });
  },
  hasRole: (...roles) => {
    const user = get().user;
    if (!user) return false;
    return roles.some((r) => user.roles.includes(r));
  },
  isGlobalAdmin: () => {
    const user = get().user;
    if (!user) return false;
    return user.roles.includes('SuperAdmin') || user.roles.includes('Admin');
  },
  isStaff: () => hasStaffRole(get().user?.roles),
  markPhoneVerified: () => {
    const user = get().user;
    if (!user) return;
    const updated = { ...user, phoneNumberConfirmed: true };
    localStorage.setItem(USER_KEY, JSON.stringify(updated));
    set({ user: updated });
  },
  updateSessionUser: (patch) => {
    const user = get().user;
    if (!user) return;
    const updated = { ...user, ...patch };
    localStorage.setItem(USER_KEY, JSON.stringify(updated));
    set({ user: updated });
  },
}));
