import { useQuery } from '@tanstack/react-query';
import { api } from '../lib/api';
import type { ApiResponse, DashboardResponse } from '../lib/types';

export function useDashboard() {
  return useQuery({
    queryKey: ['dashboard'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<DashboardResponse>>('/dashboard');
      return data.data;
    },
    refetchInterval: 60_000,
  });
}
