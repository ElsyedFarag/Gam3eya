import { useState } from 'react';
import { Send } from 'lucide-react';
import { Modal } from '../../components/ui/Modal';
import { Button } from '../../components/ui/Button';
import { UserContactSearch } from '../../components/members/UserContactSearch';
import { useLookupUser } from '../../hooks/useUsers';
import { getErrorMessage } from '../../lib/api';
import type { UserLookupResponse } from '../../lib/types';

export function InviteMemberModal({
  open,
  onClose,
  onSubmit,
  loading,
}: {
  open: boolean;
  onClose: () => void;
  onSubmit: (userId: string) => void;
  loading?: boolean;
}) {
  const [contact, setContact] = useState('');
  const [foundUser, setFoundUser] = useState<UserLookupResponse | null>(null);
  const lookupUser = useLookupUser();

  function reset() {
    setContact('');
    setFoundUser(null);
    lookupUser.reset();
  }

  function handleClose() {
    reset();
    onClose();
  }

  function handleSearch() {
    setFoundUser(null);
    lookupUser.mutate(contact.trim(), {
      onSuccess: (result) => setFoundUser(result),
    });
  }

  function handleConfirm() {
    if (!foundUser) return;
    onSubmit(foundUser.id);
    reset();
  }

  return (
    <Modal
      open={open}
      onClose={handleClose}
      title="دعوة عضو جديد"
      subtitle="العضو هيوصله إشعار بالدعوة، وهينضم فعليًا بس لما يوافق عليها"
      footer={
        <>
          <Button variant="outline" onClick={handleClose} disabled={loading}>
            إلغاء
          </Button>
          <Button onClick={handleConfirm} disabled={!foundUser} loading={loading} icon={<Send className="size-4" />}>
            إرسال الدعوة
          </Button>
        </>
      }
    >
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
    </Modal>
  );
}
