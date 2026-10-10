import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../lib/api';
import type { ApiResponse, GuarantorResponse } from '../lib/types';

export function useMemberGuarantors(groupId: string, memberId: string, enabled = true) {
  return useQuery({
    queryKey: ['guarantors', 'member', groupId, memberId],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<GuarantorResponse[]>>(
        `/groups/${groupId}/members/${memberId}/guarantors`,
      );
      return data.data;
    },
    enabled: !!groupId && !!memberId && enabled,
  });
}

export function useMyGuarantorRequests() {
  return useQuery({
    queryKey: ['guarantors', 'my-requests'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<GuarantorResponse[]>>('/guarantors/my-requests');
      return data.data;
    },
  });
}

export function useMyGuarantees() {
  return useQuery({
    queryKey: ['guarantors', 'my-guarantees'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<GuarantorResponse[]>>('/guarantors/my-guarantees');
      return data.data;
    },
  });
}

export function useRequestGuarantor(groupId: string, memberId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (guarantorUserId: string) => {
      const { data } = await api.post<ApiResponse<GuarantorResponse>>(
        `/groups/${groupId}/members/${memberId}/guarantors`,
        { guarantorUserId },
      );
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['guarantors', 'member', groupId, memberId] });
    },
  });
}

export function useRespondToGuarantorRequest() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({
      id,
      accept,
      rejectionReason,
    }: {
      id: string;
      accept: boolean;
      rejectionReason?: string;
    }) => {
      const { data } = await api.post<ApiResponse<GuarantorResponse>>(`/guarantors/${id}/respond`, {
        accept,
        rejectionReason,
      });
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['guarantors'] });
    },
  });
}

export function useRevokeGuarantor() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ id, reason }: { id: string; reason?: string }) => {
      const { data } = await api.post<ApiResponse<GuarantorResponse>>(`/guarantors/${id}/revoke`, { reason });
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['guarantors'] });
    },
  });
}
