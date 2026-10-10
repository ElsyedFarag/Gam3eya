import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../lib/api';
import { useAuthStore } from '../store/authStore';
import type { ApiResponse, FeatureFlagItem, FeatureFlagPayload } from '../lib/types';

/**
 * All flags evaluated for the signed-in user (one request, cached a minute).
 * Gate new UI with:  const on = useFeatureFlag('instant-payouts');
 * A flag that doesn't exist - or hasn't loaded yet - reads as OFF, so new
 * code behind a flag never flashes on for people who shouldn't see it.
 */
export function useFeatureFlags() {
  const isAuthenticated = useAuthStore((s) => s.isAuthenticated);
  return useQuery({
    queryKey: ['feature-flags', 'mine'],
    enabled: isAuthenticated,
    staleTime: 60_000,
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<Record<string, boolean>>>('/feature-flags');
      return data.data;
    },
  });
}

export function useFeatureFlag(key: string): boolean {
  const { data } = useFeatureFlags();
  return data?.[key] === true;
}

// ---- admin ----

export function useAdminFeatureFlags() {
  return useQuery({
    queryKey: ['feature-flags', 'admin'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<FeatureFlagItem[]>>('/feature-flags/admin');
      return data.data;
    },
  });
}

export function useSaveFeatureFlag() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ key, payload }: { key: string; payload: FeatureFlagPayload }) => {
      const { data } = await api.put<ApiResponse<FeatureFlagItem>>(
        `/feature-flags/admin/${encodeURIComponent(key)}`,
        payload,
      );
      return data.data;
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['feature-flags'] }),
  });
}
