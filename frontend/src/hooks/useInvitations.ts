import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../lib/api';
import type { ApiResponse, GroupMemberResponse, InvitationResponse, InvitationStatus, PaginatedResponse } from '../lib/types';

export function useMyInvitations(params: {
  pageNumber?: number;
  pageSize?: number;
  status?: InvitationStatus;
  enabled?: boolean;
}) {
  const { enabled = true, ...queryParams } = params;
  return useQuery({
    queryKey: ['invitations', queryParams],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<InvitationResponse>>>('/invitations', {
        params: queryParams,
      });
      return data.data;
    },
    enabled,
    placeholderData: (prev) => prev,
  });
}

export function useAcceptInvitation() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (token: string) => {
      const { data } = await api.post<ApiResponse<GroupMemberResponse>>(`/invitations/${token}/accept`);
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['invitations'] });
      qc.invalidateQueries({ queryKey: ['groups'] });
    },
  });
}

export function useRejectInvitation() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (token: string) => {
      const { data } = await api.post<ApiResponse<InvitationResponse>>(`/invitations/${token}/reject`);
      return data.data;
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['invitations'] }),
  });
}
