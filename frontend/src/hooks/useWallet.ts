import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, idempotencyHeaders } from '../lib/api';
import type {
  ApiResponse,
  MyWallet,
  WalletTopUpMethod,
  WalletTopUpInitiation,
  WalletTopUpMethodOption,
  WalletTopUpStatus,
  WalletTransactionItem,
  WalletWithdrawalItem,
  AdminInstaPayTopUpItem,
  AdminWalletWithdrawalListItem,
  InstaPayTopUp,
  NativeTopUp,
  OpenTopUpListItem,
  PaginatedResponse,
  PaymentAllocationRequestItem,
  PaymentResponse,
  WithdrawalMethod,
} from '../lib/types';

export function useMyWallet() {
  return useQuery({
    queryKey: ['wallet', 'me'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<MyWallet>>('/wallet');
      return data.data;
    },
  });
}

/** The caller's own latest withdrawal requests - explains where the reserved balance is. */
export function useMyWalletWithdrawals() {
  return useQuery({
    queryKey: ['wallet', 'me', 'withdrawals'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<WalletWithdrawalItem[]>>('/wallet/withdrawals');
      return data.data;
    },
  });
}

export function useMyWalletTransactions(pageNumber: number, pageSize = 20) {
  return useQuery({
    queryKey: ['wallet', 'me', 'transactions', pageNumber, pageSize],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<WalletTransactionItem>>>(
        '/wallet/transactions',
        { params: { pageNumber, pageSize } },
      );
      return data.data;
    },
  });
}

// A top-up's id survives the full-page trip to Paymob and back in
// sessionStorage (same tab), so WalletPage can ask the backend what became
// of it even if Paymob's return URL is missing merchant_order_id.
const PENDING_TOP_UP_KEY = 'gam3eya.pendingTopUp';
const PENDING_TOP_UP_MAX_AGE_MS = 6 * 60 * 60 * 1000;

export const pendingTopUp = {
  save(transactionId: string) {
    try {
      sessionStorage.setItem(PENDING_TOP_UP_KEY, JSON.stringify({ transactionId, startedAt: Date.now() }));
    } catch {
      /* storage unavailable - the return URL's merchant_order_id still works */
    }
  },
  read(): string | null {
    try {
      const raw = sessionStorage.getItem(PENDING_TOP_UP_KEY);
      if (!raw) return null;
      const parsed = JSON.parse(raw) as { transactionId?: string; startedAt?: number };
      if (!parsed.transactionId || !parsed.startedAt || Date.now() - parsed.startedAt > PENDING_TOP_UP_MAX_AGE_MS) {
        return null;
      }
      return parsed.transactionId;
    } catch {
      return null;
    }
  },
  clear() {
    try {
      sessionStorage.removeItem(PENDING_TOP_UP_KEY);
    } catch {
      /* ignore */
    }
  },
};

/** The trusted, DB-backed status of one of the caller's own top-ups. Exactly one of the two ids is used. */
export async function fetchWalletTopUpStatus(ids: {
  transactionId?: string | null;
  merchantOrderId?: string | null;
}): Promise<WalletTopUpStatus> {
  const path = ids.transactionId
    ? `/wallet/top-up/${encodeURIComponent(ids.transactionId)}`
    : `/wallet/top-up/by-order/${encodeURIComponent(ids.merchantOrderId ?? '')}`;
  const { data } = await api.get<ApiResponse<WalletTopUpStatus>>(path);
  return data.data;
}

/** The payment methods the server has set up (card / mobile wallets / InstaPay / Fawry). */
export function useWalletTopUpMethods() {
  return useQuery({
    queryKey: ['wallet', 'top-up-methods'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<WalletTopUpMethodOption[]>>('/wallet/top-up/methods');
      return data.data;
    },
    staleTime: 5 * 60_000,
  });
}

/** Initiates a top-up and returns the Paymob checkout URL - the caller redirects the browser there; nothing credits the wallet until Paymob's webhook confirms it later. */
export function useInitiateTopUp() {
  return useMutation({
    mutationFn: async ({
      amount,
      method,
      idempotencyKey,
    }: {
      amount: number;
      method: WalletTopUpMethod;
      idempotencyKey: string;
    }) => {
      // POST /wallet/top-up is [Idempotent] server-side: without the
      // header the filter rejects the request with 400 before the
      // handler runs at all.
      const { data } = await api.post<ApiResponse<WalletTopUpInitiation>>(
        '/wallet/top-up',
        { amount, method },
        { headers: idempotencyHeaders(idempotencyKey) },
      );
      return data.data;
    },
  });
}

export function usePayInstallmentFromWallet() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async ({
      payload,
      idempotencyKey,
    }: {
      payload: {
        groupId: string;
        groupMemberId: string;
        amount: number;
        allocations: PaymentAllocationRequestItem[];
      };
      idempotencyKey: string;
    }) => {
      const { data } = await api.post<ApiResponse<PaymentResponse>>('/wallet/pay-installment', payload, {
        headers: idempotencyHeaders(idempotencyKey),
      });
      return data.data;
    },
    onSuccess: () => {
      // The wallet balance just changed - refetched lazily whenever the
      // wallet page/topbar next reads it, rather than trying to patch
      // the cached balance here from a response that doesn't even
      // include it (PayInstallmentFromWalletCommand returns the
      // Payment, not the new balance).
      queryClient.invalidateQueries({ queryKey: ['wallet', 'me'] });
      // Unlike the gateway/cash paths (which either navigate away or
      // stay Pending until a collector confirms), this one changes the
      // installment's status immediately - the list behind this modal
      // needs to reflect that as soon as it closes.
      queryClient.invalidateQueries({ queryKey: ['installments'] });
    },
  });
}

export function useRequestWithdrawal() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async ({
      amount,
      method,
      destination,
      idempotencyKey,
    }: {
      amount: number;
      method: WithdrawalMethod;
      destination: string;
      idempotencyKey: string;
    }) => {
      // POST /wallet/withdraw is [Idempotent] too - same 400 otherwise.
      await api.post(
        '/wallet/withdraw',
        { amount, method, destination },
        { headers: idempotencyHeaders(idempotencyKey) },
      );
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['wallet', 'me'] });
    },
  });
}

export function useAdminWalletWithdrawals(status: string, pageNumber: number, pageSize = 20) {
  return useQuery({
    queryKey: ['admin', 'wallet', 'withdrawals', status, pageNumber, pageSize],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<AdminWalletWithdrawalListItem>>>(
        '/admin/wallet/withdrawals',
        { params: { status, pageNumber, pageSize } },
      );
      return data.data;
    },
  });
}

export function useReviewWalletWithdrawal() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: { withdrawalId: string; approved: boolean; rejectionReason?: string }) => {
      // POST .../review is [Idempotent] server-side (added for consistency
      // with every other money-moving admin action) - a plain approve/reject
      // button click has no retry state of its own to thread a stable key
      // through, so idempotencyHeaders() with no argument (a fresh key per
      // click) is exactly the documented case for that - see its doc
      // comment in lib/api.ts. Missing this was the actual bug: this
      // mutation predates that server-side change and never got updated to
      // match, so every approve/reject click failed with "Header
      // 'Idempotency-Key' is required for this request."
      await api.post(
        `/admin/wallet/withdrawals/${input.withdrawalId}/review`,
        {
          approved: input.approved,
          rejectionReason: input.rejectionReason,
        },
        { headers: idempotencyHeaders() },
      );
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['admin', 'wallet', 'withdrawals'] });
    },
  });
}

// ---------------------------------------------------------------------------
// Manual InstaPay top-up: transfer -> reference number -> admin verifies.
// ---------------------------------------------------------------------------

/** One InstaPay top-up. While it's UnderReview it re-checks every 15s so the screen flips to "credited" by itself. */
export function useInstaPayTopUp(transactionId: string | undefined) {
  return useQuery({
    queryKey: ['wallet', 'me', 'instapay', transactionId],
    enabled: !!transactionId,
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<InstaPayTopUp>>(`/wallet/top-up/${transactionId}/instapay`);
      return data.data;
    },
    refetchInterval: (query) => (query.state.data?.status === 'UnderReview' ? 15_000 : false),
  });
}

/** Unfinished top-ups with an in-app screen (InstaPay / mobile wallet / Fawry), so the wallet page can link back into them. */
export function useMyOpenTopUps() {
  return useQuery({
    queryKey: ['wallet', 'me', 'open-top-ups'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<OpenTopUpListItem[]>>('/wallet/top-up/open');
      return data.data;
    },
  });
}

export function useSubmitInstaPayReference() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: { transactionId: string; referenceNumber: string }) => {
      await api.post(`/wallet/top-up/${input.transactionId}/instapay/reference`, {
        referenceNumber: input.referenceNumber,
      });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['wallet', 'me'] });
    },
  });
}

export function useAdminInstaPayTopUps(status: string, pageNumber: number, pageSize = 20) {
  return useQuery({
    queryKey: ['admin', 'wallet', 'instapay-top-ups', status, pageNumber, pageSize],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<AdminInstaPayTopUpItem>>>(
        '/admin/wallet/top-ups/instapay',
        { params: { status, pageNumber, pageSize } },
      );
      return data.data;
    },
  });
}

export function useReviewInstaPayTopUp() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: { topUpId: string; approved: boolean; rejectionReason?: string }) => {
      // Same fix, same reason as useReviewWalletWithdrawal just above -
      // this endpoint is [Idempotent] server-side too.
      await api.post(
        `/admin/wallet/top-ups/${input.topUpId}/review`,
        {
          approved: input.approved,
          rejectionReason: input.rejectionReason,
        },
        { headers: idempotencyHeaders() },
      );
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['admin', 'wallet', 'instapay-top-ups'] });
    },
  });
}

// ---------------------------------------------------------------------------
// In-app mobile wallet (SMS payment link) and Fawry (reference code) top-ups.
// ---------------------------------------------------------------------------

/** One in-app wallet/Fawry top-up. Re-checks every 8s while a payment is pending so the screen flips to "credited" by itself. */
export function useNativeTopUp(transactionId: string | undefined) {
  return useQuery({
    queryKey: ['wallet', 'me', 'native-top-up', transactionId],
    enabled: !!transactionId,
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<NativeTopUp>>(`/wallet/top-up/${transactionId}/payment`);
      return data.data;
    },
    refetchInterval: (query) => {
      const stage = query.state.data?.stage;
      return stage === 'AwaitingPayment' || stage === 'Starting' ? 8_000 : false;
    },
  });
}

/** Opens the Paymob wallet payment for this top-up ("pay by SMS with your wallet number"). Credits nothing. */
export function useStartMobileWalletPayment() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: { transactionId: string; phoneNumber: string }) => {
      const { data } = await api.post<ApiResponse<{ redirectUrl: string | null }>>(
        `/wallet/top-up/${input.transactionId}/mobile-wallet`,
        { phoneNumber: input.phoneNumber },
      );
      return data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['wallet', 'me'] });
    },
  });
}

/** Issues (or returns the already-issued) Fawry reference code. */
export function useCreateFawryReference() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (transactionId: string) => {
      const { data } = await api.post<ApiResponse<{ reference: string }>>(`/wallet/top-up/${transactionId}/fawry`);
      return data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['wallet', 'me'] });
    },
  });
}
