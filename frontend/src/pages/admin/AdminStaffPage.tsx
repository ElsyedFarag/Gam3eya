import { useState } from 'react';
import toast from 'react-hot-toast';
import { useQueryClient } from '@tanstack/react-query';
import { MailPlus, Pencil, Plus, Shield, UserCheck, UserX } from 'lucide-react';
import { Badge, Card, CardHeader } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Input } from '../../components/ui/Input';
import { Modal } from '../../components/ui/Modal';
import { ConfirmDialog, EmptyState, ErrorState, Spinner } from '../../components/ui/Feedback';
import { useCreateStaff, useResendStaffInvitation, useSetStaffRoles, useStaffMembers, useStaffRoles } from '../../hooks/useStaff';
import { useSetUserActiveStatus } from '../../hooks/useAdmin';
import { getErrorMessage } from '../../lib/api';
import { formatDateTime, roleLabels } from '../../lib/utils';
import { useAuthStore } from '../../store/authStore';
import type { StaffMember, StaffRoleInfo } from '../../lib/types';

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

function RolePicker({
  catalog,
  selected,
  onToggle,
  disabled,
}: {
  catalog: StaffRoleInfo[];
  selected: string[];
  onToggle: (role: string) => void;
  disabled?: boolean;
}) {
  return (
    <div className="space-y-2">
      {catalog.map((r) => (
        <label
          key={r.role}
          className="flex cursor-pointer items-start gap-3 rounded-xl border border-nile-100 p-3 hover:bg-nile-50 dark:border-nile-800 dark:hover:bg-nile-800"
        >
          <input
            type="checkbox"
            className="mt-1 size-4"
            checked={selected.includes(r.role)}
            onChange={() => onToggle(r.role)}
            disabled={disabled}
          />
          <span>
            <span className="block text-sm font-semibold text-nile-950 dark:text-sand-50">{r.label}</span>
            <span className="block text-xs text-nile-700/70 dark:text-sand-200/70">{r.description}</span>
          </span>
        </label>
      ))}
      {selected.includes('SuperAdmin') && (
        <p className="text-xs font-semibold text-warning-700">
          مسئول النظام عنده كل الصلاحيات، منها إضافة الموظفين وتوزيع الأدوار. اختاره لأشخاص قليلين جدًا.
        </p>
      )}
    </div>
  );
}

function toggleIn(list: string[], role: string): string[] {
  return list.includes(role) ? list.filter((r) => r !== role) : [...list, role];
}

function CreateStaffModal({ open, onClose, catalog }: { open: boolean; onClose: () => void; catalog: StaffRoleInfo[] }) {
  const create = useCreateStaff();
  const [form, setForm] = useState({ firstName: '', lastName: '', email: '', phoneNumber: '' });
  const [roles, setRoles] = useState<string[]>([]);
  const [touched, setTouched] = useState(false);

  const errors = {
    firstName: form.firstName.trim() ? undefined : 'مطلوب',
    lastName: form.lastName.trim() ? undefined : 'مطلوب',
    email: EMAIL_PATTERN.test(form.email.trim()) ? undefined : 'اكتب بريد إلكتروني صحيح',
    roles: roles.length > 0 ? undefined : 'اختر دورًا واحدًا على الأقل',
  };
  const valid = !errors.firstName && !errors.lastName && !errors.email && !errors.roles;

  const close = () => {
    setForm({ firstName: '', lastName: '', email: '', phoneNumber: '' });
    setRoles([]);
    setTouched(false);
    onClose();
  };

  const submit = () => {
    setTouched(true);
    if (!valid) return;
    create.mutate(
      {
        email: form.email.trim(),
        firstName: form.firstName.trim(),
        lastName: form.lastName.trim(),
        phoneNumber: form.phoneNumber.trim() || null,
        roles,
      },
      {
        onSuccess: (result) => {
          if (result.invitationEmailSent) {
            toast.success(`تم إنشاء الحساب وإرسال رابط اختيار كلمة المرور إلى ${form.email.trim()}`);
          } else {
            toast('تم إنشاء الحساب لكن تعذّر إرسال الإيميل. استخدم "إعادة إرسال الدعوة" من القائمة.', { icon: '⚠️' });
          }
          close();
        },
        onError: (e) => toast.error(getErrorMessage(e)),
      },
    );
  };

  return (
    <Modal
      open={open}
      onClose={close}
      title="إضافة موظف إداري"
      subtitle="هيوصله إيميل برابط يختار منه كلمة المرور بنفسه - إنت مش بتحدد له كلمة مرور."
      size="lg"
      footer={
        <>
          <Button variant="outline" onClick={close} disabled={create.isPending}>
            إلغاء
          </Button>
          <Button onClick={submit} loading={create.isPending}>
            إنشاء الحساب
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        <div className="grid gap-3 sm:grid-cols-2">
          <Input label="الاسم الأول" required value={form.firstName} error={touched ? errors.firstName : undefined}
            onChange={(e) => setForm({ ...form, firstName: e.target.value })} />
          <Input label="اسم العائلة" required value={form.lastName} error={touched ? errors.lastName : undefined}
            onChange={(e) => setForm({ ...form, lastName: e.target.value })} />
        </div>
        <Input label="البريد الإلكتروني" type="email" dir="ltr" required value={form.email} error={touched ? errors.email : undefined}
          onChange={(e) => setForm({ ...form, email: e.target.value })} />
        <Input label="رقم الهاتف (اختياري)" type="tel" dir="ltr" value={form.phoneNumber}
          onChange={(e) => setForm({ ...form, phoneNumber: e.target.value })} />

        <div>
          <p className="mb-2 text-sm font-medium text-nile-900 dark:text-sand-100">الأدوار</p>
          <RolePicker catalog={catalog} selected={roles} onToggle={(r) => setRoles((cur) => toggleIn(cur, r))} />
          {touched && errors.roles && <p className="mt-1 text-xs font-medium text-danger-600">{errors.roles}</p>}
        </div>
      </div>
    </Modal>
  );
}

function EditRolesModal({ member, catalog, onClose }: { member: StaffMember; catalog: StaffRoleInfo[]; onClose: () => void }) {
  const save = useSetStaffRoles();
  const [roles, setRoles] = useState<string[]>(member.roles);

  const same = roles.length === member.roles.length && roles.every((r) => member.roles.includes(r));

  return (
    <Modal
      open
      onClose={onClose}
      title={`أدوار ${member.fullName}`}
      subtitle="التغيير بيسجّل خروج الموظف من أجهزته، وبياخد الصلاحيات الجديدة عند دخوله تاني."
      size="lg"
      footer={
        <>
          <Button variant="outline" onClick={onClose} disabled={save.isPending}>
            إلغاء
          </Button>
          <Button
            loading={save.isPending}
            disabled={same}
            onClick={() =>
              save.mutate(
                { userId: member.id, roles },
                {
                  onSuccess: () => {
                    toast.success(roles.length === 0 ? 'تم سحب كل الأدوار الإدارية' : 'تم تحديث الأدوار');
                    onClose();
                  },
                  onError: (e) => toast.error(getErrorMessage(e)),
                },
              )
            }
          >
            حفظ
          </Button>
        </>
      }
    >
      <RolePicker catalog={catalog} selected={roles} onToggle={(r) => setRoles((cur) => toggleIn(cur, r))} />
      {roles.length === 0 && (
        <p className="mt-3 text-sm font-semibold text-warning-700">
          من غير أي دور، الشخص ده هيرجع مستخدم عادي ومش هيشوف أي شاشة إدارة.
        </p>
      )}
    </Modal>
  );
}

function StaffRow({
  member,
  isSelf,
  onEdit,
  onToggleActive,
}: {
  member: StaffMember;
  isSelf: boolean;
  onEdit: () => void;
  onToggleActive: () => void;
}) {
  const resend = useResendStaffInvitation();
  const neverSignedIn = !member.lastLoginAt;

  return (
    <div className="flex flex-wrap items-center justify-between gap-3 px-5 py-4">
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-center gap-2">
          <p className="font-semibold text-nile-950 dark:text-sand-50">{member.fullName}</p>
          {isSelf && <Badge tone="info" dot={false}>أنت</Badge>}
          {member.isActive ? <Badge tone="success">نشط</Badge> : <Badge tone="danger">معطّل</Badge>}
          {neverSignedIn && member.isActive && <Badge tone="warning">لم يسجّل دخوله بعد</Badge>}
        </div>
        <p dir="ltr" className="mt-0.5 text-start text-sm text-nile-700/70 dark:text-sand-200/70">{member.email}</p>
        <div className="mt-2 flex flex-wrap gap-1.5">
          {member.roles.map((r) => (
            <Badge key={r} tone={r === 'SuperAdmin' ? 'warning' : 'neutral'} dot={false}>
              {roleLabels[r] ?? r}
            </Badge>
          ))}
        </div>
        <p className="mt-1.5 text-xs text-nile-700/50 dark:text-sand-200/50">
          آخر دخول: {member.lastLoginAt ? formatDateTime(member.lastLoginAt) : '—'}
        </p>
      </div>

      {!isSelf && (
        <div className="flex flex-wrap gap-2">
          <Button size="sm" variant="outline" icon={<Pencil className="size-3.5" />} onClick={onEdit}>
            الأدوار
          </Button>
          {neverSignedIn && member.isActive && (
            <Button
              size="sm"
              variant="outline"
              icon={<MailPlus className="size-3.5" />}
              loading={resend.isPending}
              onClick={() =>
                resend.mutate(member.id, {
                  onSuccess: () => toast.success('تم إرسال الدعوة من جديد'),
                  onError: (e) => toast.error(getErrorMessage(e)),
                })
              }
            >
              إعادة إرسال الدعوة
            </Button>
          )}
          <Button
            size="sm"
            variant={member.isActive ? 'outline' : 'primary'}
            icon={member.isActive ? <UserX className="size-3.5" /> : <UserCheck className="size-3.5" />}
            onClick={onToggleActive}
          >
            {member.isActive ? 'تعطيل' : 'تفعيل'}
          </Button>
        </div>
      )}
    </div>
  );
}

export default function AdminStaffPage() {
  const qc = useQueryClient();
  const selfId = useAuthStore((s) => s.user?.userId);
  const { data, isLoading, isError, error, refetch } = useStaffMembers();
  const { data: catalog } = useStaffRoles();
  const setStatus = useSetUserActiveStatus();

  const [creating, setCreating] = useState(false);
  const [editing, setEditing] = useState<StaffMember | null>(null);
  const [statusTarget, setStatusTarget] = useState<StaffMember | null>(null);

  const confirmStatus = () => {
    if (!statusTarget) return;
    setStatus.mutate(
      { userId: statusTarget.id, isActive: !statusTarget.isActive },
      {
        onSuccess: () => {
          toast.success(statusTarget.isActive ? 'تم تعطيل الحساب' : 'تم تفعيل الحساب');
          qc.invalidateQueries({ queryKey: ['admin', 'staff'] });
          setStatusTarget(null);
        },
        onError: (e) => toast.error(getErrorMessage(e)),
      },
    );
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">فريق الإدارة</h2>
          <p className="mt-1 max-w-2xl text-sm text-nile-700/60 dark:text-sand-200/60">
            أضف حسابات لموظفين ووزّع عليهم الأدوار، وكل واحد بيشوف بس الشاشات اللي دوره بيسمح بها. الصفحة دي متاحة لمسئول النظام فقط.
          </p>
        </div>
        <Button icon={<Plus className="size-4" />} onClick={() => setCreating(true)} disabled={!catalog}>
          إضافة موظف
        </Button>
      </div>

      <Card>
        <CardHeader title="الموظفون" subtitle={data ? `${data.length} حساب` : undefined} />
        {isLoading ? (
          <Spinner />
        ) : isError ? (
          <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
        ) : !data || data.length === 0 ? (
          <EmptyState icon={<Shield className="size-6 text-nile-500" />} title="مفيش موظفين لسه" description="أضف أول موظف من الزرار فوق." />
        ) : (
          <div className="divide-y divide-nile-100 dark:divide-nile-800">
            {data.map((m) => (
              <StaffRow
                key={m.id}
                member={m}
                isSelf={!!selfId && m.id.toLowerCase() === selfId.toLowerCase()}
                onEdit={() => setEditing(m)}
                onToggleActive={() => setStatusTarget(m)}
              />
            ))}
          </div>
        )}
      </Card>

      {catalog && (
        <Card>
          <CardHeader title="ماذا يفعل كل دور؟" />
          <div className="divide-y divide-nile-100 dark:divide-nile-800">
            {catalog.map((r) => (
              <div key={r.role} className="px-5 py-3">
                <p className="text-sm font-semibold text-nile-950 dark:text-sand-50">{r.label}</p>
                <p className="mt-0.5 text-sm text-nile-700/70 dark:text-sand-200/70">{r.description}</p>
              </div>
            ))}
          </div>
        </Card>
      )}

      {catalog && <CreateStaffModal open={creating} onClose={() => setCreating(false)} catalog={catalog} />}
      {catalog && editing && (
        // key so the picker's local state resets when switching between people.
        <EditRolesModal key={editing.id} member={editing} catalog={catalog} onClose={() => setEditing(null)} />
      )}

      <ConfirmDialog
        open={!!statusTarget}
        onClose={() => setStatusTarget(null)}
        onConfirm={confirmStatus}
        loading={setStatus.isPending}
        danger={!!statusTarget?.isActive}
        title={statusTarget?.isActive ? 'تعطيل الحساب؟' : 'تفعيل الحساب؟'}
        description={
          statusTarget?.isActive
            ? `${statusTarget.fullName} مش هيقدر يسجّل دخول، وبيتقفل عليه أي دخول حالي.`
            : `${statusTarget?.fullName ?? ''} هيقدر يسجّل دخول تاني.`
        }
        confirmLabel={statusTarget?.isActive ? 'تعطيل' : 'تفعيل'}
      />
    </div>
  );
}
