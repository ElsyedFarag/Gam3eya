import { useRef } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, idempotencyHeaders } from '../lib/api';
import type {
  ApiResponse,
  CreatePaymentPayload,
  GatewayPaymentInitiationResult,
  GatewayTransactionStatusResult,
  InitiateGatewayPaymentPayload,
  PaginatedResponse,
  PaymentMethod,
  PaymentResponse,
} from '../lib/types';

/**
 * A key that stays stable across re-renders and repeated calls, but
 * resets to a fresh value whenever `resetOn` changes - "changes" meaning
 * a new distinct user action started (a payment-recording modal opening,
 * a specific payment becoming the reverse target, ...), not merely a
 * re-render. See the doc comment on idempotencyHeaders in lib/api.ts for
 * why neither "stable forever" nor "fresh every call" is correct here.
 * Pass a primitive/stable value for `resetOn` (a boolean "is this open",
 * an id) - an inline object/array would defeat this by never being
 * reference-equal across renders.
 */
export function useIdempotencyKey(resetOn: unknown): string {
  const keyRef = useRef<string>(crypto.randomUUID());
  const previousResetOn = useRef(resetOn);

  if (previousResetOn.current !== resetOn) {
    previousResetOn.current = resetOn;
    keyRef.current = crypto.randomUUID();
  }

  return keyRef.current;
}

export function useGroupPayments(
  groupId: string,
  params: {
    pageNumber?: number;
    pageSize?: number;
    memberId?: string;
    paymentMethod?: PaymentMethod;
    isReversed?: boolean;
    from?: string;
    to?: string;
  },
) {
  return useQuery({
    queryKey: ['payments', 'group', groupId, params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<PaymentResponse>>>(
        `/groups/${groupId}/payments`,
        { params },
      );
      return data.data;
    },
    enabled: !!groupId,
    placeholderData: (prev) => prev,
  });
}

export function useMemberPayments(
  memberId: string,
  params: { pageNumber?: number; pageSize?: number; isReversed?: boolean },
) {
  return useQuery({
    queryKey: ['payments', 'member', memberId, params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<PaymentResponse>>>(
        `/members/${memberId}/payments`,
        { params },
      );
      return data.data;
    },
    enabled: !!memberId,
    placeholderData: (prev) => prev,
  });
}

export function useCreatePayment(groupId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({
      payload,
      idempotencyKey,
    }: {
      payload: CreatePaymentPayload;
      idempotencyKey: string;
    }) => {
      const { data } = await api.post<ApiResponse<PaymentResponse>>('/payments', payload, {
        headers: idempotencyHeaders(idempotencyKey),
      });
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['payments', 'group', groupId] });
      qc.invalidateQueries({ queryKey: ['installments'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      qc.invalidateQueries({ queryKey: ['reports'] });
    },
  });
}

export function useReversePayment(groupId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ id, reason, idempotencyKey }: { id: string; reason: string; idempotencyKey: string }) => {
      const { data } = await api.post<ApiResponse<PaymentResponse>>(
        `/payments/${id}/reverse`,
        { reason },
        { headers: idempotencyHeaders(idempotencyKey) },
      );
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['payments', 'group', groupId] });
      qc.invalidateQueries({ queryKey: ['installments'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
    },
  });
}

/**
 * Starts a self-service online checkout for one member's installments -
 * the backend allows any member to pay their own (see
 * InitiateGatewayPaymentCommandHandler), not just Owner/Manager/Collector.
 * On success the caller should do a full-page redirect
 * (`window.location.href = checkoutUrl`) to Paymob's hosted checkout,
 * not an in-app navigation - this is leaving the SPA entirely for a
 * third-party page, then coming back to GatewayPaymentResultPage once
 * done.
 */
export function useInitiateGatewayPayment() {
  return useMutation({
    mutationFn: async ({
      payload,
      idempotencyKey,
    }: {
      payload: InitiateGatewayPaymentPayload;
      idempotencyKey: string;
    }) => {
      const { data } = await api.post<ApiResponse<GatewayPaymentInitiationResult>>(
        '/payments/gateway/paymob/initiate',
        payload,
        { headers: idempotencyHeaders(idempotencyKey) },
      );
      return data.data;
    },
  });
}

/**
 * Polled by GatewayPaymentResultPage after the person is redirected back
 * from Paymob - deliberately keyed by merchantOrderId (our own id, echoed
 * back in the redirect URL) rather than trusting any status flag Paymob
 * itself put in that URL, since the backend is the only source of truth
 * here (see GetGatewayTransactionStatusQueryHandler). Polls every 2.5s
 * while still Pending (the webhook can arrive a moment after the
 * browser's own redirect) and stops automatically once Completed/Failed.
 */
export function useGatewayTransactionStatus(merchantOrderId: string | null) {
  return useQuery({
    queryKey: ['payments', 'gateway-status', merchantOrderId],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<GatewayTransactionStatusResult>>(
        `/payments/gateway/transactions/by-order/${merchantOrderId}`,
      );
      return data.data;
    },
    enabled: !!merchantOrderId,
    refetchInterval: (query) => (query.state.data?.status === 'Pending' ? 2500 : false),
  });
}


export async function downloadReceipt(paymentId: string, fileName: string) {
  const response = await api.get(`/payments/${paymentId}/receipt`, { responseType: 'blob' });
  const url = window.URL.createObjectURL(new Blob([response.data]));
  const link = document.createElement('a');
  link.href = url;
  link.setAttribute('download', fileName || `receipt-${paymentId}.pdf`);
  document.body.appendChild(link);
  link.click();
  link.remove();
  window.URL.revokeObjectURL(url);
}
