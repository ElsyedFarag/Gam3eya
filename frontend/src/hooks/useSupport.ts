import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, idempotencyHeaders } from '../lib/api';
import type {
  AdminSupportTicketListItem,
  ApiResponse,
  PaginatedResponse,
  SupportStats,
  SupportTicketCategory,
  SupportTicketDetail,
  SupportTicketListItem,
  SupportTicketPriority,
  SupportTicketStatus,
} from '../lib/types';

// ---- Member side ----

export function useMySupportTickets(status: SupportTicketStatus | '', pageNumber: number, pageSize = 10) {
  return useQuery({
    queryKey: ['support', 'my-tickets', status, pageNumber, pageSize],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<SupportTicketListItem>>>('/support/tickets', {
        params: { status: status || undefined, pageNumber, pageSize },
      });
      return data.data;
    },
  });
}

export function useSupportTicket(id: string | undefined) {
  return useQuery({
    queryKey: ['support', 'ticket', id],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<SupportTicketDetail>>(`/support/tickets/${id}`);
      return data.data;
    },
    enabled: !!id,
  });
}

export function useCreateSupportTicket() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: { subject: string; category: SupportTicketCategory; message: string }) => {
      const { data } = await api.post<ApiResponse<{ id: string; ticketNumber: string }>>(
        '/support/tickets',
        input,
        { headers: idempotencyHeaders() },
      );
      return data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['support', 'my-tickets'] });
    },
  });
}

export function useReplySupportTicket(ticketId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: { body: string; isInternalNote?: boolean }) => {
      await api.post(`/support/tickets/${ticketId}/messages`, input, { headers: idempotencyHeaders() });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['support', 'ticket', ticketId] });
      queryClient.invalidateQueries({ queryKey: ['support', 'my-tickets'] });
      queryClient.invalidateQueries({ queryKey: ['admin', 'support'] });
    },
  });
}

export function useCloseSupportTicket(ticketId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async () => {
      await api.post(`/support/tickets/${ticketId}/close`, {}, { headers: idempotencyHeaders() });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['support', 'ticket', ticketId] });
      queryClient.invalidateQueries({ queryKey: ['support', 'my-tickets'] });
    },
  });
}

export function useRateSupportTicket(ticketId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: { rating: number; comment?: string }) => {
      await api.post(`/support/tickets/${ticketId}/rating`, input, { headers: idempotencyHeaders() });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['support', 'ticket', ticketId] });
      queryClient.invalidateQueries({ queryKey: ['support', 'my-tickets'] });
    },
  });
}

// ---- Admin side ----

export function useAdminSupportTickets(params: {
  status?: SupportTicketStatus;
  priority?: SupportTicketPriority;
  category?: SupportTicketCategory;
  assignee?: 'me' | 'unassigned' | '';
  search?: string;
  pageNumber: number;
  pageSize?: number;
}) {
  return useQuery({
    queryKey: ['admin', 'support', 'tickets', params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<AdminSupportTicketListItem>>>(
        '/admin/support/tickets',
        {
          params: {
            status: params.status || undefined,
            priority: params.priority || undefined,
            category: params.category || undefined,
            assignee: params.assignee || undefined,
            search: params.search || undefined,
            pageNumber: params.pageNumber,
            pageSize: params.pageSize ?? 20,
          },
        },
      );
      return data.data;
    },
  });
}

export function useSupportStats() {
  return useQuery({
    queryKey: ['admin', 'support', 'stats'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<SupportStats>>('/admin/support/stats');
      return data.data;
    },
  });
}

export function useUpdateSupportTicket(ticketId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: {
      status?: SupportTicketStatus;
      priority?: SupportTicketPriority;
      assignedToUserId?: string;
      clearAssignment?: boolean;
    }) => {
      await api.post(`/admin/support/tickets/${ticketId}/update`, input, { headers: idempotencyHeaders() });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['support', 'ticket', ticketId] });
      queryClient.invalidateQueries({ queryKey: ['admin', 'support'] });
    },
  });
}
