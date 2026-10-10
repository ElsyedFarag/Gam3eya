import { useQuery } from '@tanstack/react-query';
import { api } from '../lib/api';
import type {
  ApiResponse,
  GroupFinancialReportResponse,
  GroupInstallmentsReportResponse,
  GroupMembersReportResponse,
  GroupOverdueReportResponse,
  GroupPayoutsReportResponse,
  GroupSummaryReportResponse,
} from '../lib/types';

export type ReportExportFormat = 'Pdf' | 'Excel';

/**
 * Shared by every downloadXReport function below - same blob-download
 * pattern as usePayments.ts's downloadReceipt, just parameterized over
 * the report's own URL/query params/file-name prefix. `format` picks
 * both the extension and the Content-Type the backend renders
 * (see ReportsController's /export endpoints).
 */
async function downloadReportFile(
  url: string,
  params: Record<string, string | undefined>,
  fileNamePrefix: string,
  format: ReportExportFormat,
) {
  const response = await api.get(url, {
    params: { ...params, format },
    responseType: 'blob',
  });
  const extension = format === 'Pdf' ? 'pdf' : 'xlsx';
  const blobUrl = window.URL.createObjectURL(new Blob([response.data]));
  const link = document.createElement('a');
  link.href = blobUrl;
  link.setAttribute('download', `${fileNamePrefix}.${extension}`);
  document.body.appendChild(link);
  link.click();
  link.remove();
  window.URL.revokeObjectURL(blobUrl);
}

export const downloadGroupSummaryReport = (groupId: string, format: ReportExportFormat) =>
  downloadReportFile(`/reports/groups/${groupId}/export`, {}, `summary-report-${groupId}`, format);

export const downloadGroupFinancialReport = (
  groupId: string,
  format: ReportExportFormat,
  from?: string,
  to?: string,
) =>
  downloadReportFile(
    `/reports/groups/${groupId}/financial/export`,
    { from, to },
    `financial-report-${groupId}`,
    format,
  );

export const downloadGroupMembersReport = (groupId: string, format: ReportExportFormat) =>
  downloadReportFile(`/reports/groups/${groupId}/members/export`, {}, `members-report-${groupId}`, format);

export const downloadGroupInstallmentsReport = (groupId: string, format: ReportExportFormat) =>
  downloadReportFile(
    `/reports/groups/${groupId}/installments/export`,
    {},
    `installments-report-${groupId}`,
    format,
  );

export const downloadGroupOverdueReport = (groupId: string, format: ReportExportFormat) =>
  downloadReportFile(`/reports/groups/${groupId}/overdue/export`, {}, `overdue-report-${groupId}`, format);

export const downloadGroupPayoutsReport = (groupId: string, format: ReportExportFormat) =>
  downloadReportFile(`/reports/groups/${groupId}/payouts/export`, {}, `payouts-report-${groupId}`, format);

export const downloadMemberReport = (memberId: string, format: ReportExportFormat) =>
  downloadReportFile(`/reports/members/${memberId}/export`, {}, `member-report-${memberId}`, format);

export function useGroupSummaryReport(groupId: string) {
  return useQuery({
    queryKey: ['reports', 'summary', groupId],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<GroupSummaryReportResponse>>(`/reports/groups/${groupId}`);
      return data.data;
    },
    enabled: !!groupId,
  });
}

export function useGroupFinancialReport(groupId: string, from?: string, to?: string) {
  return useQuery({
    queryKey: ['reports', 'financial', groupId, from, to],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<GroupFinancialReportResponse>>(
        `/reports/groups/${groupId}/financial`,
        { params: { from, to } },
      );
      return data.data;
    },
    enabled: !!groupId,
  });
}

export function useGroupMembersReport(groupId: string) {
  return useQuery({
    queryKey: ['reports', 'members', groupId],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<GroupMembersReportResponse>>(`/reports/groups/${groupId}/members`);
      return data.data;
    },
    enabled: !!groupId,
  });
}

export function useGroupInstallmentsReport(groupId: string) {
  return useQuery({
    queryKey: ['reports', 'installments', groupId],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<GroupInstallmentsReportResponse>>(
        `/reports/groups/${groupId}/installments`,
      );
      return data.data;
    },
    enabled: !!groupId,
  });
}

export function useGroupOverdueReport(groupId: string) {
  return useQuery({
    queryKey: ['reports', 'overdue', groupId],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<GroupOverdueReportResponse>>(`/reports/groups/${groupId}/overdue`);
      return data.data;
    },
    enabled: !!groupId,
  });
}

export function useGroupPayoutsReport(groupId: string) {
  return useQuery({
    queryKey: ['reports', 'payouts', groupId],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<GroupPayoutsReportResponse>>(`/reports/groups/${groupId}/payouts`);
      return data.data;
    },
    enabled: !!groupId,
  });
}
