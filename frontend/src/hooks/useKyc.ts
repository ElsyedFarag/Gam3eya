import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../lib/api';
import type { ApiResponse, MyKycStatus, AdminKycVerificationListItem, PaginatedResponse } from '../lib/types';

export function useMyKycStatus() {
  return useQuery({
    queryKey: ['kyc', 'me', 'status'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<MyKycStatus>>('/kyc/me/status');
      return data.data;
    },
  });
}

export function useSubmitKyc() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: { front: File; back: File; fullNameOnId?: string }) => {
      const formData = new FormData();
      formData.append('front', input.front);
      formData.append('back', input.back);
      if (input.fullNameOnId) formData.append('fullNameOnId', input.fullNameOnId);

      await api.post('/kyc/me/submit', formData);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['kyc', 'me', 'status'] });
    },
  });
}

/** Object URL for a KYC document image - caller must revoke it (see KycDocumentPreview) once done, same as any other blob URL. */
export async function fetchKycDocumentUrl(verificationId: string, side: 'front' | 'back'): Promise<string> {
  const response = await api.get(`/kyc/${verificationId}/documents/${side}`, { responseType: 'blob' });
  return window.URL.createObjectURL(response.data as Blob);
}

export function useAdminKycVerifications(status: string, pageNumber: number, pageSize = 20) {
  return useQuery({
    queryKey: ['admin', 'kyc', status, pageNumber, pageSize],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<PaginatedResponse<AdminKycVerificationListItem>>>('/admin/kyc', {
        params: { status, pageNumber, pageSize },
      });
      return data.data;
    },
  });
}

export function useReviewKyc() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (input: { verificationId: string; approved: boolean; rejectionReason?: string }) => {
      await api.post(`/admin/kyc/${input.verificationId}/review`, {
        approved: input.approved,
        rejectionReason: input.rejectionReason,
      });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['admin', 'kyc'] });
    },
  });
}
