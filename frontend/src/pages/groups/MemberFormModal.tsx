import { useEffect, useState } from 'react';
import { Modal } from '../../components/ui/Modal';
import { Button } from '../../components/ui/Button';
import { Input, Select } from '../../components/ui/Input';
import { UserContactSearch } from '../../components/members/UserContactSearch';
import { useLookupUser } from '../../hooks/useUsers';
import { getErrorMessage } from '../../lib/api';
import { memberRoleLabels } from '../../lib/utils';
import type {
  AddGroupMemberPayload,
  GroupMemberResponse,
  GroupMemberRole,
  UpdateGroupMemberPayload,
  UserLookupResponse,
} from '../../lib/types';

interface Props {
  open: boolean;
  mode: 'add' | 'edit';
  member?: GroupMemberResponse;
  onClose: () => void;
  loading?: boolean;
  onSubmitAdd?: (payload: AddGroupMemberPayload) => void;
  onSubmitEdit?: (payload: UpdateGroupMemberPayload) => void;
}

/**
 * "Add" mode used to ask the manager to paste the target user's raw
 * account GUID directly - something nobody actually has memorized or
 * handy. It now searches by email/phone instead (the same UserContactSearch
 * InviteMemberModal uses), resolving to a userId behind the scenes. Unlike
 * an invitation, this adds the member immediately without needing them to
 * accept anything - meant for a manager adding someone they've already
 * agreed with offline, not a cold invite.
 */
export function MemberFormModal({ open, mode, member, onClose, loading, onSubmitAdd, onSubmitEdit }: Props) {
  const [contact, setContact] = useState('');
  const [foundUser, setFoundUser] = useState<UserLookupResponse | null>(null);
  const [role, setRole] = useState<GroupMemberRole>('Member');
  const [collectionOrder, setCollectionOrder] = useState<string>('');
  const [contributionAmount, setContributionAmount] = useState<string>('');

  const lookupUser = useLookupUser();

  useEffect(() => {
    if (open) {
      if (mode === 'edit' && member) {
        setRole(member.role);
        setCollectionOrder(String(member.collectionOrder));
        setContributionAmount(String(member.contributionAmount));
      } else {
        setContact('');
        setFoundUser(null);
        lookupUser.reset();
        setRole('Member');
        setCollectionOrder('');
        setContributionAmount('');
      }
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [open, mode, member]);

  function handleSearch() {
    setFoundUser(null);
    lookupUser.mutate(contact.trim(), {
      onSuccess: (result) => setFoundUser(result),
    });
  }

  function handleSubmit() {
    if (mode === 'add') {
      if (!foundUser) return;
      onSubmitAdd?.({
        userId: foundUser.id,
        role,
        collectionOrder: collectionOrder ? Number(collectionOrder) : null,
        contributionAmount: contributionAmount ? Number(contributionAmount) : null,
      });
    } else {
      onSubmitEdit?.({
        role,
        collectionOrder: Number(collectionOrder),
        contributionAmount: Number(contributionAmount),
      });
    }
  }

  // A single form covers both the "search" and "final add" steps in add
  // mode, so Enter should do whichever one is next instead of always
  // re-searching once a user's already been found - otherwise Enter in
  // the role/order/amount fields would silently wipe the search result.
  function handleFormSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (mode === 'add' && !foundUser) {
      handleSearch();
    } else {
      handleSubmit();
    }
  }

  const showDetailsSection = mode === 'edit' || !!foundUser;

  return (
    <Modal
      open={open}
      onClose={onClose}
      title={mode === 'add' ? 'إضافة عضو جديد' : 'تعديل بيانات العضو'}
      subtitle={
        mode === 'add'
          ? 'هيتضاف فورًا من غير ما يحتاج يوافق على دعوة، فيا ريت تكونوا متفقين قبل كده'
          : undefined
      }
      footer={
        <>
          <Button variant="outline" onClick={onClose} disabled={loading}>
            إلغاء
          </Button>
          <Button onClick={handleFormSubmit} loading={loading} disabled={mode === 'add' && !foundUser}>
            {mode === 'add' ? 'إضافة العضو' : 'حفظ التعديلات'}
          </Button>
        </>
      }
    >
      <form onSubmit={handleFormSubmit} className="space-y-5">
        {mode === 'add' && (
          <UserContactSearch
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
        )}

        {showDetailsSection && (
          <div className={mode === 'add' ? 'animate-[scaleIn_0.15s_ease-out] space-y-4' : 'space-y-4'}>
            {mode === 'add' && (
              <div className="flex items-center gap-2.5 text-xs font-medium text-nile-700/50 dark:text-sand-200/50">
                <span className="h-px flex-1 bg-nile-100 dark:bg-nile-800" />
                شروط العضوية في الجمعية
                <span className="h-px flex-1 bg-nile-100 dark:bg-nile-800" />
              </div>
            )}
            <Select label="الدور" required value={role} onChange={(e) => setRole(e.target.value as GroupMemberRole)}>
              {Object.entries(memberRoleLabels).map(([k, v]) => (
                <option key={k} value={k}>
                  {v}
                </option>
              ))}
            </Select>
            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
              <Input
                label="ترتيب القبض"
                type="number"
                min={1}
                required={mode === 'edit'}
                hint={mode === 'add' ? 'افتراضي: أول رقم متاح' : undefined}
                value={collectionOrder}
                onChange={(e) => setCollectionOrder(e.target.value)}
              />
              <Input
                label="قيمة القسط"
                type="number"
                min={0}
                step="0.01"
                required={mode === 'edit'}
                hint={mode === 'add' ? 'افتراضي: قيمة قسط الجمعية' : undefined}
                value={contributionAmount}
                onChange={(e) => setContributionAmount(e.target.value)}
              />
            </div>
          </div>
        )}
      </form>
    </Modal>
  );
}
