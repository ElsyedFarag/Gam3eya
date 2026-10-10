import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../lib/api';
import type {
  ApiResponse,
  CreateStaffPayload,
  CreateStaffResult,
  StaffMember,
  StaffRoleInfo,
} from '../lib/types';

/** SuperAdmin only (enforced server-side). */
export function useStaffMembers() {
  return useQuery({
    queryKey: ['admin', 'staff'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<StaffMember[]>>('/admin/staff');
      return data.data;
    },
  });
}

export function useStaffRoles() {
  return useQuery({
    queryKey: ['admin', 'staff', 'roles'],
    staleTime: Infinity,
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<StaffRoleInfo[]>>('/admin/staff/roles');
      return data.data;
    },
  });
}

export function useCreateStaff() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (payload: CreateStaffPayload) => {
      const { data } = await api.post<ApiResponse<CreateStaffResult>>('/admin/staff', payload);
      return data.data;
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['admin', 'staff'] }),
  });
}

export function useSetStaffRoles() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ userId, roles }: { userId: string; roles: string[] }) => {
      await api.put(`/admin/staff/${userId}/roles`, { roles });
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['admin', 'staff'] }),
  });
}

export function useResendStaffInvitation() {
  return useMutation({
    mutationFn: async (userId: string) => {
      await api.post(`/admin/staff/${userId}/resend-invitation`);
    },
  });
}
