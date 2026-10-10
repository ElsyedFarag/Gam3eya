import { Sparkles } from 'lucide-react';
import { Modal } from '../../components/ui/Modal';
import { Button } from '../../components/ui/Button';
import { fullName, initials } from '../../lib/utils';
import type { GroupDrawResponse } from '../../lib/types';

/** Shows the outcome of a group's random draw ("قرعة"), ordered by collection turn. */
export function DrawResultModal({
  open,
  onClose,
  result,
}: {
  open: boolean;
  onClose: () => void;
  result: GroupDrawResponse | null;
}) {
  return (
    <Modal open={open} onClose={onClose} title="نتيجة القرعة" subtitle="ترتيب استلام الأعضاء تم تحديده عشوائيًا وبشكل عادل." size="md">
      {!result ? null : (
        <ol className="space-y-2">
          {result.results.map((r, i) => (
            <li
              key={r.memberId}
              className="flex items-center gap-3 rounded-xl border border-nile-100 dark:border-nile-800 bg-sand-50 dark:bg-nile-950 px-3 py-2.5"
            >
              <span className="flex size-8 shrink-0 items-center justify-center rounded-full bg-nile-800 text-sm font-bold text-white">
                {i + 1}
              </span>
              <span className="flex size-8 shrink-0 items-center justify-center rounded-full bg-nile-100 dark:bg-nile-800 text-xs font-bold text-nile-800 dark:text-sand-100">
                {initials(r.firstName ?? '', r.lastName ?? '')}
              </span>
              <span className="font-semibold text-nile-950 dark:text-sand-50">{fullName(r.firstName ?? '', r.lastName ?? '')}</span>
              <span className="ms-auto flex items-center gap-1 text-xs font-semibold text-nile-700/60 dark:text-sand-200/60">
                <Sparkles className="size-3.5" />
                المركز #{r.collectionOrder}
              </span>
            </li>
          ))}
        </ol>
      )}
      <div className="mt-5 flex justify-end">
        <Button onClick={onClose}>تمام</Button>
      </div>
    </Modal>
  );
}
