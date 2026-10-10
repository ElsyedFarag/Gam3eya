import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../lib/api';
import type {
  AddGroupMemberPayload,
  ApiResponse,
  GroupDrawResponse,
  GroupMemberQueryParameters,
  GroupMemberResponse,
  PaginatedResponse,
  UpdateGroupMemberPayload,
} from '../lib/types';

export function useGroupMembers(groupId: string, params: GroupMemberQueryParameters) {
  return useQuery({
    queryKey: ['members', groupId, params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<GroupMemberResponse>>>(
        `/groups/${groupId}/members`,
        { params },
      );
      return data.data;
    },
    enabled: !!groupId,
    placeholderData: (prev) => prev,
  });
}

export function useAddMember(groupId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (payload: AddGroupMemberPayload) => {
      const { data } = await api.post<ApiResponse<GroupMemberResponse>>(`/groups/${groupId}/members`, payload);
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['members', groupId] });
      qc.invalidateQueries({ queryKey: ['groups'] });
    },
  });
}

export function useUpdateMember(groupId: string, memberId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (payload: UpdateGroupMemberPayload) => {
      const { data } = await api.put<ApiResponse<GroupMemberResponse>>(
        `/groups/${groupId}/members/${memberId}`,
        payload,
      );
      return data.data;
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['members', groupId] }),
  });
}

function useMemberAction(groupId: string, action: 'suspend' | 'activate' | 'withdraw') {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (memberId: string) => {
      const { data } = await api.post<ApiResponse<GroupMemberResponse>>(
        `/groups/${groupId}/members/${memberId}/${action}`,
      );
      return data.data;
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['members', groupId] }),
  });
}

export const useSuspendMember = (groupId: string) => useMemberAction(groupId, 'suspend');
export const useActivateMember = (groupId: string) => useMemberAction(groupId, 'activate');
export const useWithdrawMember = (groupId: string) => useMemberAction(groupId, 'withdraw');

/** Runs the random draw ("قرعة") that assigns every active member's collection order. */
export function useRunGroupDraw(groupId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async () => {
      const { data } = await api.post<ApiResponse<GroupDrawResponse>>(`/groups/${groupId}/members/draw`);
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['members', groupId] });
      qc.invalidateQueries({ queryKey: ['groups'] });
    },
  });
}
