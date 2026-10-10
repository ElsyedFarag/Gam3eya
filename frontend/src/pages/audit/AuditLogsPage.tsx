import { useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import toast from 'react-hot-toast';
import { Download, ShieldCheck, X } from 'lucide-react';
import { Badge, Card } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Input, Select } from '../../components/ui/Input';
import { Modal } from '../../components/ui/Modal';
import { Table, type Column } from '../../components/ui/Table';
import { EmptyState, ErrorState, Pagination, Spinner } from '../../components/ui/Feedback';
import {
  downloadAuditLogsCsv,
  useAuditLogFilterOptions,
  useAuditLogs,
  type AuditLogFilters,
} from '../../hooks/useAuditLogs';
import { getErrorMessage } from '../../lib/api';
import { formatDateTime } from '../../lib/utils';
import type { AuditLogResponse } from '../../lib/types';

/** Friendly labels for the security events; anything else shows its raw code. */
const actionLabels: Record<string, string> = {
  SessionRevoked: 'إلغاء جلسة جهاز',
  OtherSessionsRevoked: 'خروج من باقي الأجهزة',
  AuthenticatorEnabled: 'تفعيل تطبيق المصادقة',
  RecoveryCodesRegenerated: 'إعادة إنشاء أكواد الاسترداد',
  WithdrawalApproved: 'الموافقة على طلب سحب',
  WithdrawalRejected: 'رفض طلب سحب',
  TopUpApproved: 'الموافقة على شحن المحفظة',
  TopUpRejected: 'رفض شحن المحفظة',
  KycApproved: 'قبول توثيق هوية',
  KycRejected: 'رفض توثيق هوية',
  UserActivated: 'تفعيل حساب مستخدم',
  UserDeactivated: 'تعطيل حساب مستخدم',
};

/** Local-midnight / end-of-day of a yyyy-mm-dd input, as UTC ISO for the API. */
function dayStartIso(date: string) {
  return date ? new Date(`${date}T00:00:00`).toISOString() : undefined;
}
function dayEndIso(date: string) {
  return date ? new Date(`${date}T23:59:59.999`).toISOString() : undefined;
}

function prettyJson(raw?: string | null): string {
  if (!raw) return '—';
  try {
    return JSON.stringify(JSON.parse(raw), null, 2);
  } catch {
    return raw;
  }
}

function JsonBlock({ title, value }: { title: string; value?: string | null }) {
  return (
    <div>
      <p className="mb-1 text-xs font-semibold text-nile-700/70 dark:text-sand-200/70">{title}</p>
      <pre
        dir="ltr"
        className="max-h-56 overflow-auto rounded-xl bg-nile-50 p-3 text-xs leading-relaxed dark:bg-nile-800"
      >
        {prettyJson(value)}
      </pre>
    </div>
  );
}

export default function AuditLogsPage() {
  // userId / entityId arrive via the URL so other admin screens can deep-link
  // here ("show everything this user did", "history of this payment").
  const [searchParams, setSearchParams] = useSearchParams();
  const userId = searchParams.get('userId') ?? '';
  const entityId = searchParams.get('entityId') ?? '';

  const [pageNumber, setPageNumber] = useState(1);
  const [entityName, setEntityName] = useState('');
  const [action, setAction] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [selected, setSelected] = useState<AuditLogResponse | null>(null);
  const [exporting, setExporting] = useState(false);

  const filters: AuditLogFilters = useMemo(
    () => ({
      entityName: entityName || undefined,
      action: action || undefined,
      userId: userId || undefined,
      entityId: entityId || undefined,
      from: dayStartIso(fromDate),
      to: dayEndIso(toDate),
    }),
    [entityName, action, userId, entityId, fromDate, toDate],
  );

  const options = useAuditLogFilterOptions();
  const { data, isLoading, isError, error, refetch } = useAuditLogs({ ...filters, pageNumber, pageSize: 20 });

  const hasFilters = Boolean(entityName || action || userId || entityId || fromDate || toDate);
  const dateRangeInvalid = Boolean(fromDate && toDate && fromDate > toDate);

  function resetFilters() {
    setEntityName('');
    setAction('');
    setFromDate('');
    setToDate('');
    setPageNumber(1);
    setSearchParams({});
  }

  async function handleExport() {
    setExporting(true);
    try {
      const { truncated, rowCount } = await downloadAuditLogsCsv(filters);
      if (truncated) {
        toast(`تم تصدير أحدث ${rowCount.toLocaleString('en')} سجل فقط - ضيّق الفلتر عشان تاخد الباقي`, {
          icon: '⚠️',
          duration: 7000,
        });
      } else {
        toast.success(`تم تصدير ${rowCount.toLocaleString('en')} سجل`);
      }
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setExporting(false);
    }
  }

  const columns: Column<AuditLogResponse>[] = [
    { header: 'التاريخ', cell: (l) => formatDateTime(l.createdAt) },
    { header: 'المستخدم', cell: (l) => l.userName ?? '—' },
    {
      header: 'الإجراء',
      cell: (l) => (
        <div>
          <span className="font-mono text-xs">{l.action}</span>
          {actionLabels[l.action] && (
            <p className="text-xs text-nile-700/70 dark:text-sand-200/70">{actionLabels[l.action]}</p>
          )}
        </div>
      ),
    },
    { header: 'الكيان', cell: (l) => <span className="font-mono text-xs">{l.entityName}</span> },
    { header: 'IP', cell: (l) => <span dir="ltr">{l.ipAddress ?? '—'}</span> },
  ];

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">سجلات التدقيق</h2>
          <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">
            سجل كامل لكل العمليات الحساسة على المنصة - اضغط على أي صف لعرض التفاصيل
          </p>
        </div>
        <Button
          variant="outline"
          loading={exporting}
          disabled={dateRangeInvalid}
          onClick={handleExport}
          icon={<Download className="size-4" />}
        >
          تصدير CSV
        </Button>
      </div>

      <Card className="p-4">
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Select
            placeholder="كل الكيانات"
            value={entityName}
            onChange={(e) => {
              setEntityName(e.target.value);
              setPageNumber(1);
            }}
          >
            {(options.data?.entityNames ?? []).map((n) => (
              <option key={n} value={n}>
                {n}
              </option>
            ))}
          </Select>
          <Select
            placeholder="كل الإجراءات"
            value={action}
            onChange={(e) => {
              setAction(e.target.value);
              setPageNumber(1);
            }}
          >
            {(options.data?.actions ?? []).map((a) => (
              <option key={a} value={a}>
                {actionLabels[a] ? `${actionLabels[a]} (${a})` : a}
              </option>
            ))}
          </Select>
          <Input
            type="date"
            aria-label="من تاريخ"
            value={fromDate}
            max={toDate || undefined}
            onChange={(e) => {
              setFromDate(e.target.value);
              setPageNumber(1);
            }}
          />
          <Input
            type="date"
            aria-label="إلى تاريخ"
            value={toDate}
            min={fromDate || undefined}
            error={dateRangeInvalid ? 'تاريخ البداية بعد النهاية' : undefined}
            onChange={(e) => {
              setToDate(e.target.value);
              setPageNumber(1);
            }}
          />
        </div>

        {(userId || entityId) && (
          <div className="mt-3 flex flex-wrap gap-2">
            {userId && <Badge tone="info">مستخدم: <span dir="ltr">{userId.slice(0, 8)}…</span></Badge>}
            {entityId && <Badge tone="info">كيان: <span dir="ltr">{entityId.slice(0, 8)}…</span></Badge>}
          </div>
        )}

        {hasFilters && (
          <button
            type="button"
            onClick={resetFilters}
            className="mt-3 inline-flex items-center gap-1 text-xs font-medium text-nile-700 hover:text-nile-900 dark:text-sand-200 dark:hover:text-sand-50"
          >
            <X className="size-3.5" /> مسح الفلاتر
          </button>
        )}
      </Card>

      <Card>
        {isLoading ? (
          <Spinner />
        ) : isError ? (
          <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState icon={<ShieldCheck className="size-6 text-nile-500" />} title="مفيش سجلات مطابقة" />
        ) : (
          <>
            <Table
              columns={columns}
              rows={data.items}
              keyExtractor={(l) => l.id}
              onRowClick={(l) => setSelected(l)}
            />
            <Pagination
              pageNumber={data.pageNumber}
              totalPages={data.totalPages}
              totalCount={data.totalCount}
              pageSize={data.pageSize}
              onPageChange={setPageNumber}
            />
          </>
        )}
      </Card>

      <Modal
        open={selected !== null}
        onClose={() => setSelected(null)}
        title="تفاصيل السجل"
        subtitle={selected ? formatDateTime(selected.createdAt) : undefined}
        size="lg"
      >
        {selected && (
          <div className="space-y-4 text-sm">
            <dl className="grid grid-cols-1 gap-x-4 gap-y-2 sm:grid-cols-2">
              <div>
                <dt className="text-xs text-nile-700/70 dark:text-sand-200/70">المستخدم</dt>
                <dd className="font-medium">{selected.userName ?? '—'}</dd>
              </div>
              <div>
                <dt className="text-xs text-nile-700/70 dark:text-sand-200/70">الإجراء</dt>
                <dd className="font-mono text-xs">{selected.action}</dd>
              </div>
              <div>
                <dt className="text-xs text-nile-700/70 dark:text-sand-200/70">الكيان</dt>
                <dd className="font-mono text-xs">{selected.entityName}</dd>
              </div>
              <div>
                <dt className="text-xs text-nile-700/70 dark:text-sand-200/70">IP</dt>
                <dd dir="ltr" className="text-start">{selected.ipAddress ?? '—'}</dd>
              </div>
              <div className="sm:col-span-2">
                <dt className="text-xs text-nile-700/70 dark:text-sand-200/70">معرّف الكيان</dt>
                <dd dir="ltr" className="select-all break-all text-start font-mono text-xs">{selected.entityId}</dd>
              </div>
              <div className="sm:col-span-2">
                <dt className="text-xs text-nile-700/70 dark:text-sand-200/70">الجهاز (User-Agent)</dt>
                <dd dir="ltr" className="break-all text-start text-xs">{selected.userAgent ?? '—'}</dd>
              </div>
            </dl>
            <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
              <JsonBlock title="القيم قبل" value={selected.oldValues} />
              <JsonBlock title="القيم بعد" value={selected.newValues} />
            </div>
            <div className="flex flex-wrap gap-3 text-xs">
              <button
                type="button"
                className="font-medium text-nile-700 underline dark:text-sand-200"
                onClick={() => {
                  setSearchParams({ userId: selected.userId });
                  setPageNumber(1);
                  setSelected(null);
                }}
              >
                كل أنشطة هذا المستخدم
              </button>
              <button
                type="button"
                className="font-medium text-nile-700 underline dark:text-sand-200"
                onClick={() => {
                  setSearchParams({ entityId: selected.entityId });
                  setPageNumber(1);
                  setSelected(null);
                }}
              >
                تاريخ هذا الكيان
              </button>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
