import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../lib/api';
import type {
  AdminAnalyticsResponse,
  AdminDashboardResponse,
  AdminGroupListItem,
  AdminPlanListItem,
  AdminPlanPayload,
  AdminSetUserSubscriptionPayload,
  AdminSubscriptionListItem,
  AdminSubscriptionStatsResponse,
  AdminUserDetailResponse,
  AdminUserListItem,
  ApiResponse,
  PaginatedResponse,
} from '../lib/types';

/** Growth, paid-subscription churn and per-group collection performance. Admin-only. */
export function useAdminAnalytics(months: number) {
  return useQuery({
    queryKey: ['admin', 'analytics', months],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<AdminAnalyticsResponse>>('/admin/analytics', {
        params: { months },
      });
      return data.data;
    },
    staleTime: 60_000,
  });
}

/** Platform-wide stats across every group/user - restricted server-side to SuperAdmin/Admin. */
export function useAdminDashboard() {
  return useQuery({
    queryKey: ['admin', 'dashboard'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<AdminDashboardResponse>>('/admin/dashboard');
      return data.data;
    },
  });
}

export function useAdminUsers(params: {
  pageNumber?: number;
  pageSize?: number;
  search?: string;
  isActive?: boolean;
}) {
  return useQuery({
    queryKey: ['admin', 'users', params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<AdminUserListItem>>>('/admin/users', {
        params,
      });
      return data.data;
    },
    placeholderData: (prev) => prev,
  });
}

export function useAdminUserDetail(userId: string | undefined) {
  return useQuery({
    queryKey: ['admin', 'users', userId],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<AdminUserDetailResponse>>(`/admin/users/${userId}`);
      return data.data;
    },
    enabled: !!userId,
  });
}

export function useSetUserActiveStatus() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ userId, isActive }: { userId: string; isActive: boolean }) => {
      await api.patch(`/admin/users/${userId}/status`, { isActive });
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'users'] });
      qc.invalidateQueries({ queryKey: ['admin', 'dashboard'] });
    },
  });
}

export function useAdminGroups(params: {
  pageNumber?: number;
  pageSize?: number;
  search?: string;
  status?: string;
}) {
  return useQuery({
    queryKey: ['admin', 'groups', params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<AdminGroupListItem>>>('/admin/groups', {
        params,
      });
      return data.data;
    },
    placeholderData: (prev) => prev,
  });
}

// ---- Subscription management (plans + per-user subscriptions) ----

/** Every plan including inactive/retired ones - unlike the public usePlans() hook. */
export function useAdminPlans() {
  return useQuery({
    queryKey: ['admin', 'plans'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<AdminPlanListItem[]>>('/admin/plans');
      return data.data;
    },
  });
}

export function useCreatePlan() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (payload: AdminPlanPayload) => {
      const { data } = await api.post<ApiResponse<AdminPlanListItem>>('/admin/plans', payload);
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'plans'] });
      // A newly created purchasable plan should also show up in the
      // public pricing list and subscription-plan pickers right away.
      qc.invalidateQueries({ queryKey: ['plans'] });
    },
  });
}

export function useUpdatePlan() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ planId, payload }: { planId: string; payload: AdminPlanPayload }) => {
      const { data } = await api.put<ApiResponse<AdminPlanListItem>>(`/admin/plans/${planId}`, payload);
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'plans'] });
      qc.invalidateQueries({ queryKey: ['plans'] });
      qc.invalidateQueries({ queryKey: ['admin', 'subscriptions'] });
    },
  });
}

export function useAdminSubscriptionStats() {
  return useQuery({
    queryKey: ['admin', 'subscriptions', 'stats'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<AdminSubscriptionStatsResponse>>('/admin/subscriptions/stats');
      return data.data;
    },
  });
}

export function useAdminSubscriptions(params: {
  pageNumber?: number;
  pageSize?: number;
  search?: string;
  planId?: string;
  status?: string;
}) {
  return useQuery({
    queryKey: ['admin', 'subscriptions', 'list', params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<AdminSubscriptionListItem>>>(
        '/admin/subscriptions',
        { params },
      );
      return data.data;
    },
    placeholderData: (prev) => prev,
  });
}

/** Grants/upgrades/downgrades/extends one user's subscription directly, bypassing Paymob. */
export function useAdminSetUserSubscription() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ userId, payload }: { userId: string; payload: AdminSetUserSubscriptionPayload }) => {
      const { data } = await api.put<ApiResponse<AdminSubscriptionListItem>>(
        `/admin/subscriptions/${userId}`,
        payload,
      );
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'subscriptions'] });
      qc.invalidateQueries({ queryKey: ['admin', 'plans'] });
    },
  });
}

export function useAdminCancelUserSubscription() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (userId: string) => {
      const { data } = await api.post<ApiResponse<AdminSubscriptionListItem>>(
        `/admin/subscriptions/${userId}/cancel`,
      );
      return data.data;
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'subscriptions'] });
      qc.invalidateQueries({ queryKey: ['admin', 'plans'] });
    },
  });
}
