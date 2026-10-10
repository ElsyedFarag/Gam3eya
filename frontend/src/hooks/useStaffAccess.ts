import { useMemo } from 'react';
import { useQuery } from '@tanstack/react-query';
import { api } from '../lib/api';
import type { ApiResponse, StaffAccess } from '../lib/types';
import type { Permission } from '../lib/permissions';
import { useAuthStore } from '../store/authStore';

/**
 * What the signed-in back-office user may open, as decided by the server (GET /admin/access).
 * `can()` is for showing/hiding UI only - every endpoint enforces its own permission regardless.
 * Non-staff accounts never call the endpoint.
 */
export function useStaffAccess() {
  const userId = useAuthStore((s) => s.user?.userId);
  const isStaff = useAuthStore((s) => s.isStaff());

  const query = useQuery({
    queryKey: ['admin', 'access', userId],
    enabled: isStaff,
    staleTime: 5 * 60_000,
    retry: false,
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<StaffAccess>>('/admin/access');
      return data.data;
    },
  });

  const permissions = useMemo(() => new Set(query.data?.permissions ?? []), [query.data]);

  return {
    isStaff,
    isLoading: isStaff && query.isLoading,
    can: (permission: Permission) => permissions.has(permission),
  };
}
