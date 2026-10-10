import { AlertCircle, Search, X } from 'lucide-react';
import { Button } from '../ui/Button';
import { cx } from '../../lib/utils';
import type { UserLookupResponse } from '../../lib/types';

/**
 * The "who am I acting on" step shared by InviteMemberModal,
 * MemberFormModal's add mode, and GuarantorsModal's request form - all
 * three used to ask for a raw account GUID nobody has memorized.
 * Centralized here so these forms can't drift into inconsistent search
 * UX again, and so this one result card gets a level of visual care that
 * wasn't worth duplicating three times over.
 *
 * Deliberately never fires a search on every keystroke - contact lookup
 * is a real API call against user data, so it waits for an explicit
 * search (button or Enter), same as all three call sites did before.
 */
export function UserContactSearch({
  contact,
  onContactChange,
  onSearch,
  isSearching,
  error,
  foundUser,
  onClearFound,
  label = 'الإيميل أو رقم الهاتف',
  hint = 'لازم يكون نفس الإيميل أو رقم الهاتف المسجّل بيه العضو في التطبيق',
}: {
  contact: string;
  onContactChange: (value: string) => void;
  onSearch: () => void;
  isSearching: boolean;
  error?: string;
  foundUser: UserLookupResponse | null;
  onClearFound: () => void;
  label?: string;
  hint?: string;
}) {
  return (
    <div>
      <span className="mb-1.5 block text-sm font-medium text-nile-900 dark:text-sand-100">{label}</span>

      <div className="flex gap-2">
        <input
          value={contact}
          onChange={(e) => onContactChange(e.target.value)}
          placeholder="example@email.com أو +201012345678"
          disabled={!!foundUser}
          className={cx(
            'w-full rounded-xl border border-nile-200 dark:border-nile-700 bg-white dark:bg-nile-900 px-3.5 py-2.5 text-sm text-nile-950 dark:text-sand-50',
            'placeholder:text-nile-950/35 dark:placeholder:text-sand-50/35 transition-colors focus:border-nile-500 focus:outline-none focus:ring-2 focus:ring-nile-500/15',
            'disabled:bg-sand-100 disabled:text-nile-700/50 dark:disabled:bg-nile-800',
            error && !foundUser && 'border-danger-600 focus:border-danger-600 focus:ring-danger-600/15',
          )}
        />
        <Button
          type="button"
          variant="outline"
          loading={isSearching}
          disabled={!contact.trim() || !!foundUser}
          icon={<Search className="size-4" />}
          onClick={onSearch}
          className="shrink-0"
        >
          بحث
        </Button>
      </div>
      <p className="mt-1.5 text-xs text-nile-700/60 dark:text-sand-200/60">{hint}</p>

      {error && !foundUser && (
        <div className="mt-3 flex items-start gap-2 rounded-xl bg-danger-100 px-3.5 py-3 text-sm font-medium text-danger-600 dark:bg-danger-600/20 dark:text-danger-100">
          <AlertCircle className="mt-0.5 size-4 shrink-0" />
          <span>{error}</span>
        </div>
      )}

      {foundUser && (
        <div className="mt-3 flex animate-[scaleIn_0.15s_ease-out] items-center justify-between gap-3 rounded-xl border border-nile-200 dark:border-nile-700 bg-gradient-to-l from-nile-50 to-white dark:from-nile-800 dark:to-nile-900 px-4 py-3">
          <div className="flex min-w-0 items-center gap-3">
            <span className="relative flex size-10 shrink-0 items-center justify-center rounded-full bg-gradient-to-br from-nile-700 to-nile-500 dark:from-nile-600 dark:to-nile-400 text-sm font-bold text-white">
              {foundUser.firstName[0]}
              {foundUser.lastName[0]}
              <span className="absolute -bottom-0.5 -left-0.5 flex size-4 items-center justify-center rounded-full border-2 border-white dark:border-nile-900 bg-success-600 text-white">
                <svg viewBox="0 0 12 12" className="size-2" fill="none">
                  <path d="M2.5 6.5 5 9l4.5-5" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" />
                </svg>
              </span>
            </span>
            <div className="min-w-0">
              <p className="truncate font-display font-bold text-nile-950 dark:text-sand-50">
                {foundUser.firstName} {foundUser.lastName}
              </p>
              <p className="truncate text-xs text-nile-700/60 dark:text-sand-200/60">
                {foundUser.maskedEmail ?? foundUser.maskedPhoneNumber}
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={onClearFound}
            className="shrink-0 rounded-lg p-1.5 text-nile-700/50 dark:text-sand-200/50 hover:bg-white hover:text-nile-950 dark:hover:bg-nile-800 dark:hover:text-sand-50"
            title="مسح النتيجة والبحث تاني"
          >
            <X className="size-4" />
          </button>
        </div>
      )}
    </div>
  );
}
