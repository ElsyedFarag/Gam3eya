import { ShieldQuestion, ShieldAlert, ShieldCheck, Shield } from 'lucide-react';
import { Badge } from './Card';
import { useTrustScore } from '../../hooks/useUsers';
import type { BadgeTone } from '../../lib/utils';
import type { TrustTier } from '../../lib/types';

const tierTone: Record<TrustTier, BadgeTone> = {
  NoHistory: 'neutral',
  Poor: 'danger',
  Fair: 'warning',
  Good: 'info',
  Excellent: 'success',
};

const tierLabel: Record<TrustTier, string> = {
  NoHistory: 'لا يوجد سجل',
  Poor: 'ضعيف',
  Fair: 'متوسط',
  Good: 'جيد',
  Excellent: 'ممتاز',
};

const tierIcon: Record<TrustTier, React.ElementType> = {
  NoHistory: ShieldQuestion,
  Poor: ShieldAlert,
  Fair: Shield,
  Good: Shield,
  Excellent: ShieldCheck,
};

/// Shows nothing (rather than an error) if the caller isn't allowed to see
/// this member's score - the backend already enforces that; a badge that
/// silently disappears for unauthorized viewers is friendlier than a
/// visible "access denied" chip cluttering a members table.
///
/// `canView` lets the caller pre-check permission (self / Owner / Manager)
/// so the request isn't fired at all for rows the viewer can't see - the
/// backend still enforces this independently, this is purely to avoid
/// spamming 403s for every other member in the list.
export function TrustBadge({ userId, canView = true }: { userId: string; canView?: boolean }) {
  const { data, isLoading, isError } = useTrustScore(userId, canView);

  if (!canView) {
    return null;
  }

  if (isLoading) {
    return <span className="inline-block h-6 w-16 animate-pulse rounded-full bg-nile-100 dark:bg-nile-800" />;
  }

  if (isError || !data) {
    return null;
  }

  const Icon = tierIcon[data.tier];

  const title = data.hasSufficientHistory
    ? `${data.summary} (${data.score}/100)`
    : data.summary;

  return (
    <span title={title}>
      <Badge tone={tierTone[data.tier]} dot={false}>
        <Icon className="size-3.5" />
        {data.hasSufficientHistory ? `${tierLabel[data.tier]} · ${data.score}` : tierLabel[data.tier]}
      </Badge>
    </span>
  );
}
