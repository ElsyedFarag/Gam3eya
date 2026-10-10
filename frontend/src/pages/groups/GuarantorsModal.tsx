import { useState } from 'react';
import toast from 'react-hot-toast';
import { ShieldPlus } from 'lucide-react';
import { Modal } from '../../components/ui/Modal';
import { Button } from '../../components/ui/Button';
import { Badge } from '../../components/ui/Card';
import { Spinner, EmptyState } from '../../components/ui/Feedback';
import { UserContactSearch } from '../../components/members/UserContactSearch';
import { useMemberGuarantors, useRequestGuarantor } from '../../hooks/useGuarantors';
import { useLookupUser } from '../../hooks/useUsers';
import { getErrorMessage } from '../../lib/api';
import { formatDate, guarantorStatusLabels, guarantorStatusTone } from '../../lib/utils';
import type { UserLookupResponse } from '../../lib/types';

/**
 * The guarantor request field used to ask for the guarantor's raw account
 * GUID directly - same problem InviteMemberModal/MemberFormModal had, now
 * fixed the same way with UserContactSearch instead of duplicating a third
 * copy of that flow.
 */
export function GuarantorsModal({
  open,
  onClose,
  groupId,
  memberId,
  memberName,
}: {
  open: boolean;
  onClose: () => void;
  groupId: string;
  memberId: string;
  memberName: string;
}) {
  const [contact, setContact] = useState('');
  const [foundUser, setFoundUser] = useState<UserLookupResponse | null>(null);

  const { data: guarantors, isLoading } = useMemberGuarantors(groupId, memberId, open);
  const requestGuarantor = useRequestGuarantor(groupId, memberId);
  const lookupUser = useLookupUser();

  function handleSearch() {
    setFoundUser(null);
    lookupUser.mutate(contact.trim(), {
      onSuccess: (result) => setFoundUser(result),
    });
  }

  function handleRequest() {
    if (!foundUser) return;
    requestGuarantor.mutate(foundUser.id, {
      onSuccess: () => {
        toast.success('تم إرسال طلب الضمان بنجاح');
        setContact('');
        setFoundUser(null);
        lookupUser.reset();
      },
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  }

  function handleFormSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!foundUser) {
      handleSearch();
    } else {
      handleRequest();
    }
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      title={`ضامنو ${memberName}`}
      subtitle="الضامن يقدر يسدد الأقساط نيابة عن العضو، وهيتنبه لو العضو اتأخر في السداد"
    >
      <div className="space-y-4">
        {isLoading ? (
          <Spinner />
        ) : !guarantors || guarantors.length === 0 ? (
          <EmptyState title="مفيش ضامنين لسه" description="اطلب ضامن للعضو ده من الفورم تحت." />
        ) : (
          <ul className="space-y-2">
            {guarantors.map((g) => (
              <li
                key={g.id}
                className="flex items-center justify-between gap-3 rounded-xl border border-nile-100 dark:border-nile-800 px-3.5 py-2.5"
              >
                <div className="min-w-0">
                  <p className="truncate text-sm font-semibold text-nile-950 dark:text-sand-50">{g.guarantorName}</p>
                  <p className="truncate text-xs text-nile-700/50 dark:text-sand-200/50">{g.guarantorEmail}</p>
                  <p className="mt-0.5 text-[11px] text-nile-700/40 dark:text-sand-200/40">طُلب بتاريخ {formatDate(g.createdAt)}</p>
                </div>
                <Badge tone={guarantorStatusTone(g.status)}>{guarantorStatusLabels[g.status]}</Badge>
              </li>
            ))}
          </ul>
        )}

        <form onSubmit={handleFormSubmit} className="space-y-3 border-t border-nile-100 dark:border-nile-800 pt-4">
          <UserContactSearch
            label="طلب ضامن جديد"
            hint="دوّر بالإيميل أو رقم الهاتف الخاص بالشخص اللي هيكون ضامن"
            contact={contact}
            onContactChange={(value) => {
              setContact(value);
              setFoundUser(null);
            }}
            onSearch={handleSearch}
            isSearching={lookupUser.isPending}
            error={lookupUser.isError ? getErrorMessage(lookupUser.error) : undefined}
            foundUser={foundUser}
            onClearFound={() => {
              setFoundUser(null);
              lookupUser.reset();
            }}
          />
          <Button
            type="submit"
            size="sm"
            loading={requestGuarantor.isPending}
            disabled={!foundUser}
            icon={<ShieldPlus className="size-4" />}
          >
            إرسال طلب الضمان
          </Button>
        </form>
      </div>
    </Modal>
  );
}
