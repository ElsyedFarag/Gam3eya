import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, idempotencyHeaders } from '../lib/api';
import type {
  ApiResponse,
  CashPaymentRequestResponse,
  CreateCashPaymentRequestPayload,
  PaginatedResponse,
} from '../lib/types';

/**
 * The collector/manager queue for a group. Defaults to PendingConfirmation
 * only (server-side default) unless a specific status is requested - pass
 * status to see history (Confirmed/Rejected/Cancelled) instead of the
 * live queue.
 */
export function useGroupCashPaymentRequests(
  groupId: string,
  params: { pageNumber?: number; pageSize?: number; status?: string } = {},
) {
  return useQuery({
    queryKey: ['cash-payment-requests', 'group', groupId, params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<CashPaymentRequestResponse>>>(
        `/groups/${groupId}/cash-payment-requests`,
        { params },
      );
      return data.data;
    },
    enabled: !!groupId,
    placeholderData: (prev) => prev,
  });
}

/** Every cash payment request the current user has ever submitted, across every group. */
export function useMyCashPaymentRequests() {
  return useQuery({
    queryKey: ['cash-payment-requests', 'my'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<CashPaymentRequestResponse[]>>(
        '/cash-payment-requests/my',
      );
      return data.data;
    },
  });
}

function invalidateCashPaymentQueries(qc: ReturnType<typeof useQueryClient>) {
  qc.invalidateQueries({ queryKey: ['cash-payment-requests'] });
  qc.invalidateQueries({ queryKey: ['installments'] });
  qc.invalidateQueries({ queryKey: ['payments'] });
  qc.invalidateQueries({ queryKey: ['dashboard'] });
  qc.invalidateQueries({ queryKey: ['reports'] });
}

/**
 * Self-service cash claim: does NOT record a Payment or affect any
 * Installment immediately - only creates a PendingConfirmation request
 * that a collector/manager must confirm. See useConfirmCashPaymentRequest.
 */
export function useRequestCashPayment(groupId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({
      payload,
      idempotencyKey,
    }: {
      payload: CreateCashPaymentRequestPayload;
      idempotencyKey: string;
    }) => {
      const { data } = await api.post<ApiResponse<CashPaymentRequestResponse>>(
        `/groups/${groupId}/cash-payment-requests`,
        payload,
        { headers: idempotencyHeaders(idempotencyKey) },
      );
      return data.data;
    },
    onSuccess: () => invalidateCashPaymentQueries(qc),
  });
}

export function useConfirmCashPaymentRequest() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ id, idempotencyKey }: { id: string; idempotencyKey: string }) => {
      const { data } = await api.post<ApiResponse<CashPaymentRequestResponse>>(
        `/cash-payment-requests/${id}/confirm`,
        {},
        { headers: idempotencyHeaders(idempotencyKey) },
      );
      return data.data;
    },
    onSuccess: () => invalidateCashPaymentQueries(qc),
  });
}

export function useRejectCashPaymentRequest() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({
      id,
      reason,
      idempotencyKey,
    }: {
      id: string;
      reason: string;
      idempotencyKey: string;
    }) => {
      const { data } = await api.post<ApiResponse<CashPaymentRequestResponse>>(
        `/cash-payment-requests/${id}/reject`,
        { reason },
        { headers: idempotencyHeaders(idempotencyKey) },
      );
      return data.data;
    },
    onSuccess: () => invalidateCashPaymentQueries(qc),
  });
}

export function useCancelCashPaymentRequest() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ id, idempotencyKey }: { id: string; idempotencyKey: string }) => {
      const { data } = await api.post<ApiResponse<CashPaymentRequestResponse>>(
        `/cash-payment-requests/${id}/cancel`,
        {},
        { headers: idempotencyHeaders(idempotencyKey) },
      );
      return data.data;
    },
    onSuccess: () => invalidateCashPaymentQueries(qc),
  });
}
