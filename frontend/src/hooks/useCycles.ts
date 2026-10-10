import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../lib/api';
import type { ApiResponse, GroupCycleResponse, GroupCycleStatus, PaginatedResponse } from '../lib/types';

export function useGroupCycles(
  groupId: string,
  params: { pageNumber?: number; pageSize?: number; status?: GroupCycleStatus },
) {
  return useQuery({
    queryKey: ['cycles', groupId, params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<GroupCycleResponse>>>(
        `/groups/${groupId}/cycles`,
        { params },
      );
      return data.data;
    },
    enabled: !!groupId,
    placeholderData: (prev) => prev,
  });
}

export function useGenerateCycles(groupId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async () => {
      const { data } = await api.post<ApiResponse<GroupCycleResponse[]>>(`/groups/${groupId}/cycles/generate`);
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['cycles', groupId] });
      qc.invalidateQueries({ queryKey: ['installments'] });
      qc.invalidateQueries({ queryKey: ['payouts'] });
      qc.invalidateQueries({ queryKey: ['groups', groupId] });
    },
  });
}
