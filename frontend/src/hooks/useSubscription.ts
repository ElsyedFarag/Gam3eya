import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, idempotencyHeaders } from '../lib/api';
import type {
  ApiResponse,
  InitiateSubscriptionPaymentPayload,
  PlanResponse,
  SubscriptionPaymentInitiationResult,
  SubscriptionResponse,
  SubscriptionTransactionStatusResult,
} from '../lib/types';

/** Public pricing list - safe to call before login (shown on a pricing/upgrade page). */
export function usePlans() {
  return useQuery({
    queryKey: ['subscriptions', 'plans'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PlanResponse[]>>('/subscriptions/plans');
      return data.data;
    },
    staleTime: 5 * 60 * 1000, // prices/limits rarely change mid-session
  });
}

/** The signed-in user's current subscription + usage against its limits. */
export function useMySubscription() {
  return useQuery({
    queryKey: ['subscriptions', 'me'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<SubscriptionResponse>>('/subscriptions/me');
      return data.data;
    },
  });
}

/**
 * Starts an online checkout via Paymob for a paid plan. On success the
 * caller should do a full-page redirect (`window.location.href =
 * checkoutUrl`) the same way group-contribution checkouts do - see
 * useInitiateGatewayPayment in usePayments.ts for why that's a real
 * navigation and not client-side routing.
 */
export function useInitiateSubscriptionCheckout() {
  return useMutation({
    mutationFn: async ({
      payload,
      idempotencyKey,
    }: {
      payload: InitiateSubscriptionPaymentPayload;
      idempotencyKey: string;
    }) => {
      const { data } = await api.post<ApiResponse<SubscriptionPaymentInitiationResult>>(
        '/subscriptions/checkout',
        payload,
        { headers: idempotencyHeaders(idempotencyKey) },
      );
      return data.data;
    },
  });
}

/**
 * Polled by SubscriptionCheckoutResultPage after the redirect back from
 * Paymob - same trust model as useGatewayTransactionStatus: only the
 * merchantOrderId from the URL is used, and the actual status always
 * comes from our own DB (set exclusively by the HMAC-verified webhook).
 */
export function useSubscriptionCheckoutStatus(merchantOrderId: string | null) {
  return useQuery({
    queryKey: ['subscriptions', 'checkout-status', merchantOrderId],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<SubscriptionTransactionStatusResult>>(
        `/subscriptions/checkout/by-order/${merchantOrderId}`,
      );
      return data.data;
    },
    enabled: !!merchantOrderId,
    refetchInterval: (query) => (query.state.data?.status === 'Pending' ? 2500 : false),
  });
}

/**
 * Cancels renewal only - access to the already-paid-for period keeps
 * working until it actually ends (see backend CancelSubscriptionCommand).
 */
export function useCancelSubscription() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (idempotencyKey: string) => {
      const { data } = await api.post<ApiResponse<SubscriptionResponse>>(
        '/subscriptions/cancel',
        {},
        { headers: idempotencyHeaders(idempotencyKey) },
      );
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['subscriptions', 'me'] });
    },
  });
}
