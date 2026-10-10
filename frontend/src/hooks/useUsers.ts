import { useMutation, useQuery } from '@tanstack/react-query';
import { api } from '../lib/api';
import type { ApiResponse, TrustScoreResponse, UserLookupResponse } from '../lib/types';

export function useTrustScore(userId: string | undefined, enabled = true) {
  return useQuery({
    queryKey: ['trust-score', userId],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<TrustScoreResponse>>(`/users/${userId}/trust-score`);
      return data.data;
    },
    enabled: !!userId && enabled,
    staleTime: 5 * 60_000,
    retry: false,
  });
}

/** يدور على مستخدم بالإيميل أو رقم الهاتف بالظبط - مستخدم في دعوة عضو جديد بدل معرفة الـ User ID. */
export function useLookupUser() {
  return useMutation({
    mutationFn: async (contact: string) => {
      const { data } = await api.get<ApiResponse<UserLookupResponse>>('/users/lookup', {
        params: { contact },
      });
      return data.data;
    },
  });
}
