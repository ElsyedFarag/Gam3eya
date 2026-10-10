import { useQuery } from '@tanstack/react-query';
import { api } from '../lib/api';
import type {
  ApiResponse,
  AuditLogFilterOptions,
  AuditLogResponse,
  PaginatedResponse,
} from '../lib/types';

export interface AuditLogFilters {
  entityName?: string;
  entityId?: string;
  userId?: string;
  action?: string;
  /** ISO timestamps (UTC). */
  from?: string;
  to?: string;
}

export function useAuditLogs(params: AuditLogFilters & { pageNumber?: number; pageSize?: number }) {
  return useQuery({
    queryKey: ['audit-logs', params],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<AuditLogResponse>>>('/audit-logs', { params });
      return data.data;
    },
    placeholderData: (prev) => prev,
  });
}

/** Distinct entity names / actions that exist in the log, for the filter dropdowns. */
export function useAuditLogFilterOptions() {
  return useQuery({
    queryKey: ['audit-logs', 'filters'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<AuditLogFilterOptions>>('/audit-logs/filters');
      return data.data;
    },
    staleTime: 5 * 60 * 1000,
  });
}

/**
 * Downloads the CSV for the given filters. Returns whether the server cut
 * the export off at its row cap, so the caller can warn that the file is
 * partial.
 */
export async function downloadAuditLogsCsv(filters: AuditLogFilters): Promise<{ truncated: boolean; rowCount: number }> {
  const response = await api.get('/audit-logs/export', { params: filters, responseType: 'blob' });

  const disposition = response.headers['content-disposition'] as string | undefined;
  const fileName = disposition?.match(/filename="?([^";]+)"?/)?.[1] ?? 'audit-logs.csv';

  const url = window.URL.createObjectURL(response.data as Blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  link.click();
  window.URL.revokeObjectURL(url);

  return {
    truncated: response.headers['x-export-truncated'] === 'true',
    rowCount: Number(response.headers['x-export-row-count'] ?? 0),
  };
}
