import type { ReactNode } from 'react';
import { useFeatureFlag } from '../hooks/useFeatureFlags';

/** Renders `children` only when the flag is on for the current user. */
export default function FeatureGate({
  flag,
  children,
  fallback = null,
}: {
  flag: string;
  children: ReactNode;
  fallback?: ReactNode;
}) {
  return useFeatureFlag(flag) ? <>{children}</> : <>{fallback}</>;
}
