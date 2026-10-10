import { useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '../lib/api';
import type { ApiResponse, GroupImportPreview, GroupImportResult } from '../lib/types';

function formWith(file: File) {
  const form = new FormData();
  form.append('file', file);
  return form;
}

/** Dry run: validates the workbook row by row and changes nothing. */
export function useGroupImportPreview() {
  return useMutation({
    mutationFn: async (file: File) => {
      const { data } = await api.post<ApiResponse<GroupImportPreview>>('/admin/import/groups/preview', formWith(file));
      return data.data;
    },
  });
}

/** Creates the group + invitations. The server re-validates everything itself. */
export function useGroupImportCommit() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (file: File) => {
      const { data } = await api.post<ApiResponse<GroupImportResult>>('/admin/import/groups/commit', formWith(file));
      return data.data;
    },
    onSuccess: () => {
      void qc.invalidateQueries({ queryKey: ['admin'] });
      void qc.invalidateQueries({ queryKey: ['groups'] });
    },
  });
}

/** Downloads the .xlsx template through the authenticated client (a plain link would carry no token). */
export async function downloadGroupImportTemplate() {
  const response = await api.get('/admin/import/groups/template', { responseType: 'blob' });
  const url = window.URL.createObjectURL(response.data as Blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = 'gam3eya-group-import-template.xlsx';
  link.click();
  window.URL.revokeObjectURL(url);
}
