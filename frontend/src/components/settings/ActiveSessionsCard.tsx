import toast from 'react-hot-toast';
import { Laptop, LogOut, Smartphone } from 'lucide-react';
import { Card, CardHeader } from '../ui/Card';
import { Button } from '../ui/Button';
import {
  getErrorMessage,
  useRevokeOtherSessions,
  useRevokeSession,
  useSessions,
} from '../../hooks/useAuth';
import { formatDateTime, timeAgo } from '../../lib/utils';

function isMobileLabel(label: string) {
  return /iPhone|iPad|Android/i.test(label);
}

export default function ActiveSessionsCard() {
  const { data: sessions, isLoading, isError } = useSessions();
  const revokeSession = useRevokeSession();
  const revokeOthers = useRevokeOtherSessions();

  const hasOthers = (sessions ?? []).some((s) => !s.isCurrent);

  function handleRevoke(id: string) {
    revokeSession.mutate(id, {
      onSuccess: () => toast.success('تم تسجيل الخروج من الجهاز.'),
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  }

  function handleRevokeOthers() {
    revokeOthers.mutate(undefined, {
      onSuccess: (r) => toast.success(`تم تسجيل الخروج من ${r.revokedCount} جهاز.`),
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  }

  return (
    <Card>
      <CardHeader
        title="الأجهزة المسجّل دخول منها"
        subtitle="لو فيه جهاز مش بتعرفه، سجّل خروجه فورًا وغيّر كلمة المرور"
      />
      <div className="space-y-3 p-5">
        {isLoading ? (
          <p className="text-sm text-nile-700/70 dark:text-sand-200/70">جاري التحميل...</p>
        ) : isError ? (
          <p className="text-sm text-danger-600">تعذر تحميل الأجهزة. حاول مرة أخرى.</p>
        ) : (
          <>
            <ul className="space-y-2">
              {(sessions ?? []).map((s) => {
                const Icon = isMobileLabel(s.deviceLabel) ? Smartphone : Laptop;
                return (
                  <li
                    key={s.id}
                    className="flex items-center gap-3 rounded-xl border border-nile-100 px-3 py-3 dark:border-nile-700"
                  >
                    <Icon className="size-5 shrink-0 text-nile-700 dark:text-sand-200" />
                    <div className="min-w-0 flex-1">
                      <p className="truncate text-sm font-semibold">
                        {s.deviceLabel}
                        {s.isCurrent && (
                          <span className="mr-2 rounded-full bg-success-50 px-2 py-0.5 text-xs text-success-700">
                            هذا الجهاز
                          </span>
                        )}
                      </p>
                      <p className="text-xs text-nile-700/70 dark:text-sand-200/70" dir="ltr">
                        {s.ipAddress ?? '—'}
                      </p>
                      <p className="text-xs text-nile-700/70 dark:text-sand-200/70">
                        آخر نشاط {timeAgo(s.lastActiveAt)} · دخول منذ {formatDateTime(s.signedInAt)}
                      </p>
                    </div>
                    {!s.isCurrent && (
                      <Button
                        size="sm"
                        variant="outline"
                        loading={revokeSession.isPending && revokeSession.variables === s.id}
                        onClick={() => handleRevoke(s.id)}
                        icon={<LogOut className="size-4" />}
                      >
                        خروج
                      </Button>
                    )}
                  </li>
                );
              })}
            </ul>
            {hasOthers && (
              <Button
                variant="danger"
                className="w-full"
                loading={revokeOthers.isPending}
                onClick={handleRevokeOthers}
                icon={<LogOut className="size-4" />}
              >
                تسجيل الخروج من كل الأجهزة الأخرى
              </Button>
            )}
          </>
        )}
      </div>
    </Card>
  );
}
