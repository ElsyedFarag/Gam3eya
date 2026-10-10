import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, getErrorMessage, tokenStorage } from '../lib/api';
import { useAuthStore } from '../store/authStore';
import type {
  AcceptTermsResult,
  ApiResponse,
  AuthUser,
  ChangePasswordPayload,
  ConfirmEmailPayload,
  ConfirmEnableTwoFactorPayload,
  DisableTwoFactorPayload,
  ForgotPasswordPayload,
  RecoveryCodesResult,
  RevokeOtherSessionsResult,
  SetupAuthenticatorResult,
  SessionInfo,
  LoginPayload,
  LoginResult,
  RegisterPayload,
  RegisterResult,
  RequestPhoneVerificationPayload,
  RequestPhoneVerificationResult,
  ResendEmailConfirmationPayload,
  ResendLoginTwoFactorPayload,
  ResendRegistrationPhoneOtpPayload,
  ResetPasswordPayload,
  TermsStatusResult,
  TwoFactorStatusDetailsResult,
  TwoFactorStatusResult,
  UpdateMyProfilePayload,
  UserProfile,
  VerifyLoginTwoFactorPayload,
  VerifyPhoneNumberPayload,
  VerifyPhoneNumberResult,
  VerifyRegistrationPhonePayload,
} from '../lib/types';

type SetSessionFn = (
  user: AuthUser,
  accessToken: string,
  refreshToken: string,
  requiresTermsAcceptance?: boolean,
) => void;

/// A completed login (either no 2FA, or the 2FA step already passed) - starts a real session.
function applySession(setSession: SetSessionFn, result: LoginResult) {
  setSession(
    {
      userId: result.userId!,
      firstName: result.firstName!,
      lastName: result.lastName!,
      email: result.email!,
      phoneNumber: result.phoneNumber!,
      phoneNumberConfirmed: !!result.phoneNumberConfirmed,
      roles: result.roles!,
    },
    result.accessToken!,
    result.refreshToken!,
    result.requiresTermsAcceptance,
  );
}

export function useLogin() {
  const setSession = useAuthStore((s) => s.setSession);
  return useMutation({
    mutationFn: async (payload: LoginPayload) => {
      const { data } = await api.post<ApiResponse<LoginResult>>('/auth/login', payload);
      return data.data;
    },
    onSuccess: (result) => {
      // If 2FA is required, don't start a session yet - the caller (LoginPage)
      // switches to the code-entry step using result.challengeToken.
      if (!result.requiresTwoFactor) {
        applySession(setSession, result);
      }
    },
  });
}

export function useVerifyLoginTwoFactor() {
  const setSession = useAuthStore((s) => s.setSession);
  return useMutation({
    mutationFn: async (payload: VerifyLoginTwoFactorPayload) => {
      const { data } = await api.post<ApiResponse<LoginResult>>('/auth/2fa/verify', payload);
      return data.data;
    },
    onSuccess: (result) => applySession(setSession, result),
  });
}

export function useResendLoginTwoFactor() {
  return useMutation({
    mutationFn: async (payload: ResendLoginTwoFactorPayload) => {
      const { data } = await api.post<ApiResponse<RequestPhoneVerificationResult>>(
        '/auth/2fa/resend',
        payload,
      );
      return data.data;
    },
  });
}

export function useTwoFactorStatus() {
  return useQuery({
    queryKey: ['auth', '2fa-status'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<TwoFactorStatusDetailsResult>>('/auth/2fa/status');
      return data.data;
    },
  });
}

/// Active sessions (one row per signed-in device). The caller's own refresh
/// token goes in the X-Refresh-Token header - not the URL, so it can't end
/// up in access logs - purely so the server can flag "this device".
export function useSessions() {
  return useQuery({
    queryKey: ['auth', 'sessions'],
    queryFn: async () => {
      const refreshToken = tokenStorage.getRefreshToken();
      const { data } = await api.get<ApiResponse<SessionInfo[]>>('/auth/sessions', {
        headers: refreshToken ? { 'X-Refresh-Token': refreshToken } : undefined,
      });
      return data.data;
    },
  });
}

export function useRevokeSession() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (sessionId: string) => {
      await api.delete(`/auth/sessions/${sessionId}`);
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['auth', 'sessions'] }),
  });
}

export function useRevokeOtherSessions() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async () => {
      const { data } = await api.post<ApiResponse<RevokeOtherSessionsResult>>(
        '/auth/sessions/revoke-others',
        { refreshToken: tokenStorage.getRefreshToken() ?? '' },
      );
      return data.data;
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['auth', 'sessions'] }),
  });
}

export function useSetupAuthenticator() {
  return useMutation({
    mutationFn: async (payload: { password: string }) => {
      const { data } = await api.post<ApiResponse<SetupAuthenticatorResult>>(
        '/auth/2fa/authenticator/setup',
        payload,
      );
      return data.data;
    },
  });
}

export function useConfirmAuthenticator() {
  return useMutation({
    mutationFn: async (payload: { code: string }) => {
      const { data } = await api.post<ApiResponse<RecoveryCodesResult>>(
        '/auth/2fa/authenticator/confirm',
        payload,
      );
      return data.data;
    },
  });
}

export function useRegenerateRecoveryCodes() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (payload: { password: string }) => {
      const { data } = await api.post<ApiResponse<RecoveryCodesResult>>(
        '/auth/2fa/recovery-codes/regenerate',
        payload,
      );
      return data.data;
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['auth', '2fa-status'] }),
  });
}

export function useEnableTwoFactor() {
  return useMutation({
    mutationFn: async () => {
      const { data } = await api.post<ApiResponse<RequestPhoneVerificationResult>>('/auth/2fa/enable');
      return data.data;
    },
  });
}

export function useConfirmEnableTwoFactor() {
  return useMutation({
    mutationFn: async (payload: ConfirmEnableTwoFactorPayload) => {
      const { data } = await api.post<ApiResponse<TwoFactorStatusResult>>(
        '/auth/2fa/enable/confirm',
        payload,
      );
      return data.data;
    },
  });
}

export function useDisableTwoFactor() {
  return useMutation({
    mutationFn: async (payload: DisableTwoFactorPayload) => {
      const { data } = await api.post<ApiResponse<TwoFactorStatusResult>>('/auth/2fa/disable', payload);
      return data.data;
    },
  });
}

/// Changing the password revokes every refresh token server-side
/// (including this device's), so the caller clears the local session right
/// after a successful call rather than waiting for the next silent-refresh
/// attempt to fail.
export function useChangePassword() {
  const clearSession = useAuthStore((s) => s.clearSession);
  return useMutation({
    mutationFn: async (payload: ChangePasswordPayload) => {
      await api.post('/auth/change-password', payload);
    },
    onSuccess: () => {
      clearSession();
    },
  });
}

// Registering no longer starts a session by itself - the account still
// needs its email confirmed before /auth/login will issue real tokens
// (see LoginCommandHandler). RegisterPage uses the plain result (userId,
// phoneOtpSent, ...) to drive its own inline phone-OTP step instead.
export function useRegister() {
  return useMutation({
    mutationFn: async (payload: RegisterPayload) => {
      const { data } = await api.post<ApiResponse<RegisterResult>>('/auth/register', payload);
      return data.data;
    },
  });
}

/// Inline second step on the registration page: confirms the OTP sent by
/// POST /auth/register (or re-sent via useResendRegistrationPhoneOtp).
/// Unauthenticated - identified by userId, not a bearer token.
export function useVerifyRegistrationPhone() {
  return useMutation({
    mutationFn: async (payload: VerifyRegistrationPhonePayload) => {
      const { data } = await api.post<ApiResponse<VerifyPhoneNumberResult>>(
        '/auth/register/verify-phone',
        payload,
      );
      return data.data;
    },
  });
}

export function useResendRegistrationPhoneOtp() {
  return useMutation({
    mutationFn: async (payload: ResendRegistrationPhoneOtpPayload) => {
      const { data } = await api.post<ApiResponse<RequestPhoneVerificationResult>>(
        '/auth/register/resend-phone-otp',
        payload,
      );
      return data.data;
    },
  });
}

export function useMyProfile() {
  return useQuery({
    queryKey: ['users', 'me'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<UserProfile>>('/users/me');
      return data.data;
    },
  });
}

export function useUpdateMyProfile() {
  const queryClient = useQueryClient();
  const updateSessionUser = useAuthStore((s) => s.updateSessionUser);
  return useMutation({
    mutationFn: async (payload: UpdateMyProfilePayload) => {
      const { data } = await api.put<ApiResponse<UserProfile>>('/users/me', payload);
      return data.data;
    },
    onSuccess: (profile) => {
      queryClient.setQueryData(['users', 'me'], profile);
      // Keep the sidebar/header (which reads the name from AuthUser, not
      // this query) in sync without needing a page reload.
      updateSessionUser({ firstName: profile.firstName, lastName: profile.lastName });
    },
  });
}

/// Sends the chosen file as multipart/form-data to POST /users/me/avatar.
/// Axios sets the multipart boundary itself once it sees a FormData body,
/// so this deliberately does NOT set a Content-Type header (doing so
/// manually would drop the boundary parameter and the request would fail
/// server-side model binding for the IFormFile).
export function useUploadMyAvatar() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (file: File) => {
      const formData = new FormData();
      formData.append('file', file);
      const { data } = await api.post<ApiResponse<UserProfile>>('/users/me/avatar', formData);
      return data.data;
    },
    onSuccess: (profile) => {
      queryClient.setQueryData(['users', 'me'], profile);
    },
  });
}

export function useRemoveMyAvatar() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async () => {
      const { data } = await api.delete<ApiResponse<UserProfile>>('/users/me/avatar');
      return data.data;
    },
    onSuccess: (profile) => {
      queryClient.setQueryData(['users', 'me'], profile);
    },
  });
}

/**
 * Triggers a browser download of GET /users/me/data-export rather than
 * returning the data to render - the endpoint itself returns a raw
 * file (see UsersController.GetMyDataExport), not an ApiResponse, so
 * this isn't a useQuery the way the rest of this file's reads are.
 */
export async function downloadMyDataExport(): Promise<void> {
  const response = await api.get('/users/me/data-export', { responseType: 'blob' });

  const disposition = response.headers['content-disposition'] as string | undefined;
  const fileName = disposition?.match(/filename="?([^"]+)"?/)?.[1] ?? 'gam3eya-my-data.json';

  const url = window.URL.createObjectURL(response.data as Blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  link.click();
  window.URL.revokeObjectURL(url);
}

export function useRequestAccountDeletion() {
  return useMutation({
    mutationFn: async () => {
      await api.post('/users/me/deletion-request');
    },
  });
}

export function useForgotPassword() {
  return useMutation({
    mutationFn: async (payload: ForgotPasswordPayload) => {
      await api.post('/auth/forgot-password', payload);
    },
  });
}

export function useResetPassword() {
  return useMutation({
    mutationFn: async (payload: ResetPasswordPayload) => {
      await api.post('/auth/reset-password', payload);
    },
  });
}

export function useConfirmEmail() {
  return useMutation({
    mutationFn: async (payload: ConfirmEmailPayload) => {
      await api.post('/auth/confirm-email', payload);
    },
  });
}

/// For someone stuck at "confirm your email first" on the login page -
/// see LoginCommandHandler's EmailConfirmed check - who lost the
/// original link from RegisterCommandHandler or let it expire.
export function useResendEmailConfirmation() {
  return useMutation({
    mutationFn: async (payload: ResendEmailConfirmationPayload) => {
      await api.post('/auth/resend-email-confirmation', payload);
    },
  });
}

export function useRequestPhoneVerification() {
  return useMutation({
    mutationFn: async (payload: RequestPhoneVerificationPayload) => {
      const { data } = await api.post<ApiResponse<RequestPhoneVerificationResult>>(
        '/auth/phone/request-otp',
        payload,
      );
      return data.data;
    },
  });
}

export function useVerifyPhoneNumber() {
  const markPhoneVerified = useAuthStore((s) => s.markPhoneVerified);
  return useMutation({
    mutationFn: async (payload: VerifyPhoneNumberPayload) => {
      const { data } = await api.post<ApiResponse<VerifyPhoneNumberResult>>(
        '/auth/phone/verify-otp',
        payload,
      );
      return data.data;
    },
    onSuccess: () => markPhoneVerified(),
  });
}

export function useLogout() {
  const clearSession = useAuthStore((s) => s.clearSession);
  return () => {
    clearSession();
  };
}

/// Checked once on app boot (see App.tsx) for an already-stored token -
/// covers the case where CurrentTermsVersion was bumped server-side while
/// this session's token is still otherwise valid, which /auth/login's
/// one-time RequiresTermsAcceptance flag can't catch after the fact.
export function useTermsStatus(enabled: boolean) {
  return useQuery({
    queryKey: ['auth', 'terms-status'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<TermsStatusResult>>('/auth/terms-status');
      return data.data;
    },
    enabled,
    staleTime: Infinity,
  });
}

export function useAcceptTerms() {
  const setRequiresTermsAcceptance = useAuthStore((s) => s.setRequiresTermsAcceptance);
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async () => {
      const { data } = await api.post<ApiResponse<AcceptTermsResult>>('/auth/accept-terms');
      return data.data;
    },
    onSuccess: () => {
      setRequiresTermsAcceptance(false);
      queryClient.invalidateQueries({ queryKey: ['auth', 'terms-status'] });
    },
  });
}

export { getErrorMessage };
