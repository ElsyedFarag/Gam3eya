import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../lib/api';
import { useRealtimeStore } from '../store/realtimeStore';
import type { ApiResponse, NotificationResponse, PaginatedResponse } from '../lib/types';

export function useNotifications(params: { pageNumber?: number; pageSize?: number; isRead?: boolean }) {
  const realtimeConnected = useRealtimeStore((s) => s.connected);
  return useQuery({
    queryKey: ['notifications', params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<NotificationResponse>>>('/notifications', {
        params,
      });
      return data.data;
    },
    placeholderData: (prev) => prev,
    // Pushes arrive over the socket while it's up, so polling only needs to be
    // a slow safety net then; it returns to 45 s the moment the socket drops.
    refetchInterval: realtimeConnected ? 5 * 60_000 : 45_000,
  });
}

export function useMarkNotificationRead() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (id: string) => {
      const { data } = await api.post<ApiResponse<NotificationResponse>>(`/notifications/${id}/read`);
      return data.data;
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['notifications'] }),
  });
}

export function useMarkAllNotificationsRead() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async () => {
      const { data } = await api.post<ApiResponse<number>>('/notifications/read-all');
      return data.data;
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['notifications'] }),
  });
}
