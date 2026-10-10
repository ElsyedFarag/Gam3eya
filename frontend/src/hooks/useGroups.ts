import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../lib/api';
import type { ApiResponse, GroupQueryParameters, GroupRequestPayload, GroupResponse, PaginatedResponse } from '../lib/types';

export function useGroups(params: GroupQueryParameters) {
  return useQuery({
    queryKey: ['groups', params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<GroupResponse>>>('/groups', { params });
      return data.data;
    },
    placeholderData: (prev) => prev,
  });
}

export function useGroup(id?: string) {
  return useQuery({
    queryKey: ['groups', id],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<GroupResponse>>(`/groups/${id}`);
      return data.data;
    },
    enabled: !!id,
  });
}

export function useCreateGroup() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (payload: GroupRequestPayload) => {
      const { data } = await api.post<ApiResponse<GroupResponse>>('/groups', payload);
      return data.data;
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['groups'] }),
  });
}

export function useUpdateGroup(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (payload: GroupRequestPayload) => {
      const { data } = await api.put<ApiResponse<GroupResponse>>(`/groups/${id}`, payload);
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['groups'] });
    },
  });
}

function useGroupLifecycleAction(action: 'activate' | 'pause' | 'resume' | 'complete' | 'cancel') {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (id: string) => {
      const { data } = await api.post<ApiResponse<GroupResponse>>(`/groups/${id}/${action}`);
      return data.data;
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['groups'] }),
  });
}

export const useActivateGroup = () => useGroupLifecycleAction('activate');
export const usePauseGroup = () => useGroupLifecycleAction('pause');
export const useResumeGroup = () => useGroupLifecycleAction('resume');
export const useCompleteGroup = () => useGroupLifecycleAction('complete');
export const useCancelGroup = () => useGroupLifecycleAction('cancel');

export function useCreateInvitation(groupId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (invitedUserId: string) => {
      const { data } = await api.post<ApiResponse<string>>(`/groups/${groupId}/invitations`, { invitedUserId });
      return data.data;
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['invitations'] }),
  });
}
