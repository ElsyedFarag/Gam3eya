import { useQuery } from '@tanstack/react-query';
import { api } from '../lib/api';
import type { ApiResponse, InstallmentResponse, InstallmentStatus, PaginatedResponse } from '../lib/types';

export function useGroupInstallments(
  groupId: string,
  params: { pageNumber?: number; pageSize?: number; status?: InstallmentStatus },
) {
  return useQuery({
    queryKey: ['installments', 'group', groupId, params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<InstallmentResponse>>>(
        `/groups/${groupId}/installments`,
        { params },
      );
      return data.data;
    },
    enabled: !!groupId,
    placeholderData: (prev) => prev,
  });
}

export function useMemberInstallments(
  memberId: string,
  params: { pageNumber?: number; pageSize?: number; status?: InstallmentStatus },
) {
  return useQuery({
    queryKey: ['installments', 'member', memberId, params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<InstallmentResponse>>>(
        `/members/${memberId}/installments`,
        { params },
      );
      return data.data;
    },
    enabled: !!memberId,
    placeholderData: (prev) => prev,
  });
}

export function useOverdueInstallments(params: { pageNumber?: number; pageSize?: number; groupId?: string }) {
  return useQuery({
    queryKey: ['installments', 'overdue', params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<InstallmentResponse>>>(
        '/installments/overdue',
        { params },
      );
      return data.data;
    },
    placeholderData: (prev) => prev,
  });
}

export function useUpcomingInstallments(params: {
  pageNumber?: number;
  pageSize?: number;
  groupId?: string;
  daysAhead?: number;
}) {
  return useQuery({
    queryKey: ['installments', 'upcoming', params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<InstallmentResponse>>>(
        '/installments/upcoming',
        { params },
      );
      return data.data;
    },
    placeholderData: (prev) => prev,
  });
}
