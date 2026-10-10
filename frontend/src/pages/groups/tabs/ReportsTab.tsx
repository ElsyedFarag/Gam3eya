import { useState } from 'react';
import toast from 'react-hot-toast';
import { Download, FileSpreadsheet, FileText } from 'lucide-react';
import { Badge } from '../../../components/ui/Card';
import { Table, type Column } from '../../../components/ui/Table';
import { ErrorState, Spinner, EmptyState } from '../../../components/ui/Feedback';
import {
  useGroupFinancialReport,
  useGroupInstallmentsReport,
  useGroupMembersReport,
  useGroupOverdueReport,
  useGroupPayoutsReport,
  downloadGroupFinancialReport,
  downloadGroupInstallmentsReport,
  downloadGroupMembersReport,
  downloadGroupOverdueReport,
  downloadGroupPayoutsReport,
  type ReportExportFormat,
} from '../../../hooks/useReports';
import { getErrorMessage } from '../../../lib/api';
import {
  formatCurrency,
  formatDate,
  fullName,
  installmentStatusLabels,
  installmentStatusTone,
  memberRoleLabels,
  memberStatusLabels,
  memberStatusTone,
  paymentMethodLabels,
  payoutStatusLabels,
  payoutStatusTone,
} from '../../../lib/utils';
import type {
  Currency,
  InstallmentReportLine,
  MemberReportLine,
  OverdueInstallmentReportLine,
  PayoutReportLine,
} from '../../../lib/types';
import { cx } from '../../../lib/utils';

const subTabs = [
  { key: 'financial', label: 'مالي' },
  { key: 'members', label: 'الأعضاء' },
  { key: 'installments', label: 'الأقساط' },
  { key: 'overdue', label: 'المتأخرات' },
  { key: 'payouts', label: 'المستحقات' },
];

export function ReportsTab({ groupId, currency }: { groupId: string; currency: Currency }) {
  const [sub, setSub] = useState('financial');

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap gap-1.5">
        {subTabs.map((t) => (
          <button
            key={t.key}
            onClick={() => setSub(t.key)}
            className={cx(
              'rounded-lg px-3.5 py-1.5 text-sm font-medium transition-colors',
              sub === t.key ? 'bg-nile-900 text-white' : 'bg-sand-100 dark:bg-nile-800 text-nile-700 dark:text-sand-200 hover:bg-nile-100 dark:hover:bg-nile-700',
            )}
          >
            {t.label}
          </button>
        ))}
      </div>

      {sub === 'financial' && <FinancialSection groupId={groupId} currency={currency} />}
      {sub === 'members' && <MembersSection groupId={groupId} currency={currency} />}
      {sub === 'installments' && <InstallmentsSection groupId={groupId} currency={currency} />}
      {sub === 'overdue' && <OverdueSection groupId={groupId} currency={currency} />}
      {sub === 'payouts' && <PayoutsSection groupId={groupId} currency={currency} />}
    </div>
  );
}

function StatBox({ label, value, tone }: { label: string; value: string; tone?: 'success' | 'danger' | 'warning' | 'info' }) {
  const toneClasses = {
    success: 'bg-success-100 text-success-600 dark:bg-success-600/20 dark:text-success-100',
    danger: 'bg-danger-100 text-danger-600 dark:bg-danger-600/20 dark:text-danger-100',
    warning: 'bg-warning-100 text-warning-600 dark:bg-warning-600/20 dark:text-warning-100',
    info: 'bg-info-100 text-info-600 dark:bg-info-600/20 dark:text-info-100',
  };
  return (
    <div className={cx('rounded-xl p-4', tone ? toneClasses[tone] : 'bg-sand-100 text-nile-900 dark:bg-nile-800 dark:text-sand-100')}>
      <p className="text-xs opacity-70">{label}</p>
      <p className="mt-1 font-display text-lg font-bold">{value}</p>
    </div>
  );
}

/**
 * "تصدير PDF" / "تصدير Excel" pair used at the top of every report
 * section. Each button tracks its own loading state independently (so
 * clicking PDF doesn't grey out the Excel button too) and surfaces
 * download failures via toast rather than failing silently - a report
 * export is a deliberate action the person is waiting on, unlike
 * background data fetches elsewhere in the app.
 */
function ExportButtons({ onExport }: { onExport: (format: ReportExportFormat) => Promise<void> }) {
  const [pending, setPending] = useState<ReportExportFormat | null>(null);

  async function handleClick(format: ReportExportFormat) {
    if (pending) return;
    setPending(format);
    try {
      await onExport(format);
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setPending(null);
    }
  }

  return (
    <div className="flex items-center gap-2">
      <button
        type="button"
        onClick={() => handleClick('Pdf')}
        disabled={pending !== null}
        className="flex items-center gap-1.5 rounded-lg border border-nile-100 dark:border-nile-800 bg-white dark:bg-nile-900 px-3 py-1.5 text-xs font-semibold text-nile-900 dark:text-sand-100 transition-colors hover:bg-sand-50 dark:hover:bg-nile-800 disabled:opacity-50"
      >
        {pending === 'Pdf' ? <Download className="size-3.5 animate-pulse" /> : <FileText className="size-3.5" />}
        PDF
      </button>
      <button
        type="button"
        onClick={() => handleClick('Excel')}
        disabled={pending !== null}
        className="flex items-center gap-1.5 rounded-lg border border-nile-100 dark:border-nile-800 bg-white dark:bg-nile-900 px-3 py-1.5 text-xs font-semibold text-nile-900 dark:text-sand-100 transition-colors hover:bg-sand-50 dark:hover:bg-nile-800 disabled:opacity-50"
      >
        {pending === 'Excel' ? <Download className="size-3.5 animate-pulse" /> : <FileSpreadsheet className="size-3.5" />}
        Excel
      </button>
    </div>
  );
}

function FinancialSection({ groupId, currency }: { groupId: string; currency: Currency }) {
  const { data, isLoading, isError, error, refetch } = useGroupFinancialReport(groupId);
  if (isLoading) return <Spinner />;
  if (isError) return <ErrorState message={getErrorMessage(error)} onRetry={refetch} />;
  if (!data) return null;

  return (
    <div className="space-y-4">
      <div className="flex items-center justify-end">
        <ExportButtons onExport={(format) => downloadGroupFinancialReport(groupId, format)} />
      </div>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <StatBox label="إجمالي المحصّل" value={formatCurrency(data.totalCollected, currency)} tone="success" />
        <StatBox label="عدد الدفعات" value={String(data.paymentsCount)} />
        <StatBox label="إجمالي المعكوس" value={formatCurrency(data.totalReversed, currency)} tone="danger" />
        <StatBox label="نسبة التحصيل" value={`${data.collectionRatePercentage.toFixed(0)}%`} tone="info" />
        <StatBox label="إجمالي المستحق" value={formatCurrency(data.totalOutstanding, currency)} tone="warning" />
        <StatBox label="إجمالي المستحقات المصروفة" value={formatCurrency(data.totalPayouts, currency)} />
        <StatBox label="عدد المستحقات" value={String(data.payoutsCount)} />
      </div>
      {Object.keys(data.collectedByPaymentMethod).length > 0 && (
        <div className="rounded-xl border border-nile-100 dark:border-nile-800 p-4">
          <p className="mb-3 text-sm font-semibold text-nile-950 dark:text-sand-50">التحصيل حسب طريقة الدفع</p>
          <div className="space-y-2">
            {Object.entries(data.collectedByPaymentMethod).map(([method, amount]) => (
              <div key={method} className="flex items-center justify-between text-sm">
                <span className="text-nile-700/70 dark:text-sand-200/70">{paymentMethodLabels[method as keyof typeof paymentMethodLabels] ?? method}</span>
                <span className="font-semibold text-nile-950 dark:text-sand-50">{formatCurrency(amount, currency)}</span>
              </div>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}

function MembersSection({ groupId, currency }: { groupId: string; currency: Currency }) {
  const { data, isLoading, isError, error, refetch } = useGroupMembersReport(groupId);
  if (isLoading) return <Spinner />;
  if (isError) return <ErrorState message={getErrorMessage(error)} onRetry={refetch} />;
  if (!data || data.members.length === 0) return <EmptyState title="مفيش بيانات أعضاء" />;

  const columns: Column<MemberReportLine>[] = [
    { header: 'العضو', cell: (m) => fullName(m.firstName, m.lastName) },
    { header: 'الدور', cell: (m) => memberRoleLabels[m.role] },
    { header: 'الحالة', cell: (m) => <Badge tone={memberStatusTone(m.status)}>{memberStatusLabels[m.status]}</Badge> },
    { header: 'إجمالي المستحق', cell: (m) => formatCurrency(m.totalDue, currency) },
    { header: 'إجمالي المدفوع', cell: (m) => formatCurrency(m.totalPaid, currency) },
    {
      header: 'المتبقي',
      cell: (m) => <span className={m.totalOutstanding > 0 ? 'font-semibold text-danger-600 dark:text-danger-100' : ''}>{formatCurrency(m.totalOutstanding, currency)}</span>,
    },
    { header: 'أقساط متأخرة', cell: (m) => m.overdueInstallmentsCount },
    { header: 'استلم المستحق؟', cell: (m) => (m.hasReceivedPayout ? <Badge tone="success" dot={false}>نعم</Badge> : <Badge tone="neutral" dot={false}>لا</Badge>) },
  ];

  return (
    <div className="-mx-5 overflow-hidden border-y border-nile-100 dark:border-nile-800 sm:mx-0 sm:rounded-xl sm:border">
      <div className="flex items-center justify-end border-b border-nile-100 dark:border-nile-800 bg-sand-50 dark:bg-nile-950/50 px-4 py-3 sm:px-3">
        <ExportButtons onExport={(format) => downloadGroupMembersReport(groupId, format)} />
      </div>
      <Table columns={columns} rows={data.members} keyExtractor={(m) => m.memberId} />
    </div>
  );
}

function InstallmentsSection({ groupId, currency }: { groupId: string; currency: Currency }) {
  const { data, isLoading, isError, error, refetch } = useGroupInstallmentsReport(groupId);
  if (isLoading) return <Spinner />;
  if (isError) return <ErrorState message={getErrorMessage(error)} onRetry={refetch} />;
  if (!data || data.items.length === 0) return <EmptyState title="مفيش أقساط لسه" />;

  const columns: Column<InstallmentReportLine>[] = [
    { header: 'الدورة', cell: (i) => `#${i.cycleNumber}` },
    { header: 'العضو', cell: (i) => fullName(i.memberFirstName, i.memberLastName) },
    { header: 'القيمة', cell: (i) => formatCurrency(i.amount, currency) },
    { header: 'المدفوع', cell: (i) => formatCurrency(i.paidAmount, currency) },
    { header: 'المتبقي', cell: (i) => formatCurrency(i.remainingAmount, currency) },
    { header: 'الاستحقاق', cell: (i) => formatDate(i.dueDate) },
    { header: 'الحالة', cell: (i) => <Badge tone={installmentStatusTone(i.status)}>{installmentStatusLabels[i.status]}</Badge> },
  ];

  return (
    <div className="space-y-3">
      <div className="flex items-center justify-end">
        <ExportButtons onExport={(format) => downloadGroupInstallmentsReport(groupId, format)} />
      </div>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        <StatBox label="إجمالي القيمة" value={formatCurrency(data.totalAmount, currency)} />
        <StatBox label="إجمالي المدفوع" value={formatCurrency(data.totalPaid, currency)} tone="success" />
        <StatBox label="إجمالي المتبقي" value={formatCurrency(data.totalRemaining, currency)} tone="warning" />
      </div>
      <div className="-mx-5 overflow-hidden border-y border-nile-100 dark:border-nile-800 sm:mx-0 sm:rounded-xl sm:border">
        <Table columns={columns} rows={data.items} keyExtractor={(i) => i.installmentId} />
      </div>
    </div>
  );
}

function OverdueSection({ groupId, currency }: { groupId: string; currency: Currency }) {
  const { data, isLoading, isError, error, refetch } = useGroupOverdueReport(groupId);
  if (isLoading) return <Spinner />;
  if (isError) return <ErrorState message={getErrorMessage(error)} onRetry={refetch} />;
  if (!data || data.items.length === 0) return <EmptyState title="مفيش متأخرات 🎉" description="كل الأعضاء ملتزمين بالمواعيد." />;

  const columns: Column<OverdueInstallmentReportLine>[] = [
    { header: 'الدورة', cell: (i) => `#${i.cycleNumber}` },
    { header: 'العضو', cell: (i) => fullName(i.memberFirstName, i.memberLastName) },
    { header: 'المتبقي', cell: (i) => formatCurrency(i.remainingAmount, currency) },
    { header: 'تاريخ الاستحقاق', cell: (i) => formatDate(i.dueDate) },
    {
      header: 'أيام التأخير',
      cell: (i) => <Badge tone="danger" dot={false}>{i.daysOverdue} يوم</Badge>,
    },
  ];

  return (
    <div className="space-y-3">
      <div className="flex items-center justify-end">
        <ExportButtons onExport={(format) => downloadGroupOverdueReport(groupId, format)} />
      </div>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        <StatBox label="عدد الأقساط المتأخرة" value={String(data.overdueCount)} tone="danger" />
        <StatBox label="عدد الأعضاء المتأثرين" value={String(data.affectedMembersCount)} tone="warning" />
        <StatBox label="إجمالي المبلغ المتأخر" value={formatCurrency(data.totalOverdueAmount, currency)} tone="danger" />
      </div>
      <div className="-mx-5 overflow-hidden border-y border-nile-100 dark:border-nile-800 sm:mx-0 sm:rounded-xl sm:border">
        <Table columns={columns} rows={data.items} keyExtractor={(i) => i.installmentId} />
      </div>
    </div>
  );
}

function PayoutsSection({ groupId, currency }: { groupId: string; currency: Currency }) {
  const { data, isLoading, isError, error, refetch } = useGroupPayoutsReport(groupId);
  if (isLoading) return <Spinner />;
  if (isError) return <ErrorState message={getErrorMessage(error)} onRetry={refetch} />;
  if (!data || data.items.length === 0) return <EmptyState title="مفيش مستحقات لسه" />;

  const columns: Column<PayoutReportLine>[] = [
    { header: 'الدورة', cell: (p) => `#${p.cycleNumber}` },
    { header: 'المستفيد', cell: (p) => fullName(p.beneficiaryFirstName, p.beneficiaryLastName) },
    { header: 'القيمة', cell: (p) => formatCurrency(p.amount, currency) },
    { header: 'التاريخ', cell: (p) => formatDate(p.payoutDate) },
    { header: 'الحالة', cell: (p) => <Badge tone={payoutStatusTone(p.status)}>{payoutStatusLabels[p.status]}</Badge> },
  ];

  return (
    <div className="space-y-3">
      <div className="flex items-center justify-end">
        <ExportButtons onExport={(format) => downloadGroupPayoutsReport(groupId, format)} />
      </div>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        <StatBox label="إجمالي المصروف" value={formatCurrency(data.totalPaid, currency)} tone="success" />
        <StatBox label="إجمالي المعلّق" value={formatCurrency(data.totalPending, currency)} tone="warning" />
        <StatBox label="إجمالي الملغى" value={formatCurrency(data.totalCancelled, currency)} tone="danger" />
      </div>
      <div className="-mx-5 overflow-hidden border-y border-nile-100 dark:border-nile-800 sm:mx-0 sm:rounded-xl sm:border">
        <Table columns={columns} rows={data.items} keyExtractor={(p) => p.payoutId} />
      </div>
    </div>
  );
}
