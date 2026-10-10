import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, idempotencyHeaders } from '../lib/api';
import type {
  ApiResponse,
  PaginatedResponse,
  PayPayoutPayload,
  PayoutResponse,
  PayoutStatus,
  RequestVodafoneCashPayoutPayload,
} from '../lib/types';

export function useGroupPayouts(
  groupId: string,
  params: { pageNumber?: number; pageSize?: number; status?: PayoutStatus; cycleId?: string },
) {
  return useQuery({
    queryKey: ['payouts', groupId, params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<PayoutResponse>>>(`/groups/${groupId}/payouts`, {
        params,
      });
      return data.data;
    },
    enabled: !!groupId,
    placeholderData: (prev) => prev,
  });
}

export function usePayPayout(groupId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: PayPayoutPayload }) => {
      const { data } = await api.post<ApiResponse<PayoutResponse>>(`/payouts/${id}/pay`, payload, {
        headers: idempotencyHeaders(),
      });
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['payouts', groupId] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      qc.invalidateQueries({ queryKey: ['reports'] });
    },
  });
}

/**
 * Beneficiary self-service claim - unlike usePayPayout (an Owner/Manager
 * doing it on the beneficiary's behalf), this is the beneficiary
 * claiming their own payout. Both credit the exact same way now though:
 * straight into the beneficiary's in-system wallet (see
 * PayoutWalletCredit on the backend) - no external transfer, no wallet
 * number to provide.
 */
export function useRequestVodafoneCashPayout(groupId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: RequestVodafoneCashPayoutPayload }) => {
      const { data } = await api.post<ApiResponse<PayoutResponse>>(
        `/payouts/${id}/request-vodafone-cash`,
        payload,
        { headers: idempotencyHeaders() },
      );
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['payouts', groupId] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      qc.invalidateQueries({ queryKey: ['reports'] });
      qc.invalidateQueries({ queryKey: ['notifications'] });
    },
  });
}

export function useCancelPayout(groupId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ id, reason }: { id: string; reason: string }) => {
      const { data } = await api.post<ApiResponse<PayoutResponse>>(
        `/payouts/${id}/cancel`,
        { reason },
        { headers: idempotencyHeaders() },
      );
      return data.data;
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['payouts', groupId] }),
  });
}
