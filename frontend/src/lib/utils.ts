import type {
  CashPaymentRequestStatus,
  Currency,
  Frequency,
  GroupCycleStatus,
  GroupMemberRole,
  GroupMemberStatus,
  GroupStatus,
  GuarantorStatus,
  InstallmentStatus,
  InvitationStatus,
  NotificationType,
  PaymentMethod,
  PayoutStatus,
} from './types';

// Latin digits read faster in financial tables even inside an Arabic UI,
// so every numeral formatter below pins the Unicode numbering system to
// "latn" while keeping Arabic month/word formatting.
const AR_LATN = 'ar-EG-u-nu-latn';

export function formatCurrency(amount: number, currency: Currency | string = 'EGP'): string {
  try {
    return new Intl.NumberFormat(AR_LATN, {
      style: 'currency',
      currency: currency,
      maximumFractionDigits: 2,
    }).format(amount);
  } catch {
    return `${amount.toLocaleString(AR_LATN)} ${currency}`;
  }
}

export function formatNumber(n: number): string {
  return new Intl.NumberFormat(AR_LATN).format(n);
}

/**
 * Rounds a monetary amount to whole cents. Plain JS float sums (e.g. two
 * allocation amounts of 0.1 + 0.2) can land on values like
 * 0.30000000000000004 - the backend validates money with exact `decimal`
 * equality (see CreatePaymentCommandValidator), so any amount sent to the
 * API must be pre-rounded here first or a technically-"balanced" split in
 * the UI can still get rejected by the server as not summing exactly.
 */
export function roundToCents(amount: number): number {
  return Math.round((amount + Number.EPSILON) * 100) / 100;
}

// Every timestamp from the API is UTC (see the backend's DateTime.UtcNow
// convention). Deliberately *not* pinning a fixed display timezone here -
// the person asked for dates/times shown in whatever timezone their own
// device is actually set to (wherever they physically are), not a fixed
// one - so these intentionally omit `timeZone`, which makes
// Intl.DateTimeFormat fall back to the runtime's local timezone. A
// browser/OS set to the wrong timezone will show the wrong local time,
// same as any other app that works this way - that's a device-configuration
// issue on the viewer's end, not something to compensate for here.
export function formatDate(date?: string | null): string {
  if (!date) return '—';
  return new Intl.DateTimeFormat(AR_LATN, {
    year: 'numeric',
    month: 'short',
    day: 'numeric',
  }).format(new Date(date));
}

export function formatDateTime(date?: string | null): string {
  if (!date) return '—';
  return new Intl.DateTimeFormat(AR_LATN, {
    year: 'numeric',
    month: 'short',
    day: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  }).format(new Date(date));
}

/**
 * The calendar date (YYYY-MM-DD) an ISO UTC timestamp falls on *in Cairo*,
 * for populating an `<input type="date">`. Using the raw
 * `.toISOString().slice(0, 10)` (UTC's own calendar date) here would show
 * the wrong day for any UTC timestamp within Cairo's +02:00/+03:00 offset
 * of local midnight - e.g. an installment due at 2026-01-01T00:00:00Z is
 * already 2026-01-01 02:00 in Cairo, which happens to agree, but
 * 2026-01-01T22:30:00Z is already 2026-01-02 in Cairo while UTC still
 * reads 2026-01-01.
 */
/**
 * The calendar date (YYYY-MM-DD) an ISO UTC timestamp falls on *in the
 * viewer's own local timezone*, for populating an `<input type="date">`.
 * Using the raw `.toISOString().slice(0, 10)` (UTC's own calendar date)
 * would show the wrong day whenever local midnight and UTC midnight fall
 * on different calendar dates - e.g. late-evening local times.
 */
export function toInputDate(date?: string | null): string {
  if (!date) return '';
  const parts = new Intl.DateTimeFormat('en-CA', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(new Date(date));
  const get = (type: string) => parts.find((p) => p.type === type)?.value ?? '';
  return `${get('year')}-${get('month')}-${get('day')}`;
}

export function timeAgo(date: string): string {
  const seconds = Math.floor((Date.now() - new Date(date).getTime()) / 1000);
  const rtf = new Intl.RelativeTimeFormat('ar', { numeric: 'auto' });
  const ranges: [number, Intl.RelativeTimeFormatUnit][] = [
    [60, 'second'],
    [60, 'minute'],
    [24, 'hour'],
    [7, 'day'],
    [4.34524, 'week'],
    [12, 'month'],
    [Number.POSITIVE_INFINITY, 'year'],
  ];
  let value = seconds;
  let unit: Intl.RelativeTimeFormatUnit = 'second';
  let divisor = 1;
  for (const [range, u] of ranges) {
    if (Math.abs(value) < range) {
      unit = u;
      break;
    }
    value = Math.floor(value / range);
    divisor *= range;
  }
  const finalValue = Math.floor(seconds / divisor) * -1;
  return rtf.format(finalValue, unit);
}

// ===================== Arabic labels =====================

export const groupStatusLabels: Record<GroupStatus, string> = {
  Draft: 'مسودة',
  Pending: 'قيد الانتظار',
  Active: 'نشطة',
  Paused: 'متوقفة مؤقتًا',
  Completed: 'مكتملة',
  Cancelled: 'ملغاة',
};

export const frequencyLabels: Record<Frequency, string> = {
  Weekly: 'أسبوعي',
  BiWeekly: 'كل أسبوعين',
  Monthly: 'شهري',
};

export const currencyLabels: Record<Currency, string> = {
  EGP: 'جنيه مصري',
  USD: 'دولار أمريكي',
  EUR: 'يورو',
  GBP: 'جنيه إسترليني',
};

export const memberRoleLabels: Record<GroupMemberRole, string> = {
  Owner: 'مالك',
  Manager: 'مدير',
  Collector: 'محصّل',
  Member: 'عضو',
  Viewer: 'مشاهد',
};

export const memberStatusLabels: Record<GroupMemberStatus, string> = {
  Active: 'نشط',
  Suspended: 'موقوف',
  Withdrawn: 'منسحب',
  Completed: 'مكتمل',
};

export const cycleStatusLabels: Record<GroupCycleStatus, string> = {
  Pending: 'قيد الانتظار',
  Active: 'نشطة',
  Completed: 'مكتملة',
  Cancelled: 'ملغاة',
};

export const installmentStatusLabels: Record<InstallmentStatus, string> = {
  Pending: 'مستحق',
  PartiallyPaid: 'مدفوع جزئيًا',
  Paid: 'مدفوع',
  Overdue: 'متأخر',
  Cancelled: 'ملغى',
};

export const invitationStatusLabels: Record<InvitationStatus, string> = {
  Pending: 'قيد الانتظار',
  Accepted: 'مقبولة',
  Rejected: 'مرفوضة',
  Expired: 'منتهية',
  Cancelled: 'ملغاة',
};

export const notificationTypeLabels: Record<NotificationType, string> = {
  General: 'عام',
  Invitation: 'دعوة',
  Payment: 'دفعة',
  Installment: 'قسط',
  Group: 'جمعية',
  Cycle: 'دورة',
  System: 'نظام',
  Support: 'دعم فني',
};

export const paymentMethodLabels: Record<PaymentMethod, string> = {
  Cash: 'نقدًا',
  VodafoneCash: 'فودافون كاش',
  CreditCard: 'بطاقة ائتمان',
  Other: 'أخرى',
};

export const payoutStatusLabels: Record<PayoutStatus, string> = {
  Pending: 'قيد الانتظار',
  Paid: 'مدفوع',
  Cancelled: 'ملغى',
  Failed: 'فشلت آخر محاولة صرف',
};

export const roleLabels: Record<string, string> = {
  SuperAdmin: 'مسئول النظام',
  Admin: 'مشرف عام',
  Finance: 'مسئول مالي',
  Support: 'الدعم الفني',
  Compliance: 'مسئول توثيق الهوية',
  Auditor: 'مراجع (قراءة فقط)',
  User: 'مستخدم',
};

export type BadgeTone = 'neutral' | 'success' | 'warning' | 'danger' | 'info';

export function groupStatusTone(status: GroupStatus): BadgeTone {
  switch (status) {
    case 'Active':
      return 'success';
    case 'Paused':
      return 'warning';
    case 'Completed':
      return 'info';
    case 'Cancelled':
      return 'danger';
    default:
      return 'neutral';
  }
}

export function memberStatusTone(status: GroupMemberStatus): BadgeTone {
  switch (status) {
    case 'Active':
      return 'success';
    case 'Suspended':
      return 'warning';
    case 'Withdrawn':
    case 'Completed':
      return 'neutral';
    default:
      return 'neutral';
  }
}

export function installmentStatusTone(status: InstallmentStatus): BadgeTone {
  switch (status) {
    case 'Paid':
      return 'success';
    case 'PartiallyPaid':
      return 'info';
    case 'Overdue':
      return 'danger';
    case 'Cancelled':
      return 'neutral';
    default:
      return 'warning';
  }
}

export function payoutStatusTone(status: PayoutStatus): BadgeTone {
  switch (status) {
    case 'Paid':
      return 'success';
    case 'Cancelled':
    case 'Failed':
      return 'danger';
    default:
      return 'warning';
  }
}

export function invitationStatusTone(status: InvitationStatus): BadgeTone {
  switch (status) {
    case 'Accepted':
      return 'success';
    case 'Rejected':
    case 'Cancelled':
      return 'danger';
    case 'Expired':
      return 'neutral';
    default:
      return 'warning';
  }
}

export function cycleStatusTone(status: GroupCycleStatus): BadgeTone {
  switch (status) {
    case 'Active':
      return 'info';
    case 'Completed':
      return 'success';
    case 'Cancelled':
      return 'danger';
    default:
      return 'neutral';
  }
}

export const guarantorStatusLabels: Record<GuarantorStatus, string> = {
  PendingConsent: 'بانتظار الموافقة',
  Active: 'نشط',
  Rejected: 'مرفوض',
  Revoked: 'ملغى',
};

export function guarantorStatusTone(status: GuarantorStatus): BadgeTone {
  switch (status) {
    case 'Active':
      return 'success';
    case 'PendingConsent':
      return 'warning';
    case 'Rejected':
    case 'Revoked':
      return 'danger';
    default:
      return 'neutral';
  }
}

export const cashPaymentRequestStatusLabels: Record<CashPaymentRequestStatus, string> = {
  PendingConfirmation: 'بانتظار التأكيد',
  Confirmed: 'تم التأكيد',
  Rejected: 'مرفوض',
  Cancelled: 'ملغى',
};

export function cashPaymentRequestStatusTone(status: CashPaymentRequestStatus): BadgeTone {
  switch (status) {
    case 'Confirmed':
      return 'success';
    case 'PendingConfirmation':
      return 'warning';
    case 'Rejected':
    case 'Cancelled':
      return 'danger';
    default:
      return 'neutral';
  }
}

export function initials(firstName?: string | null, lastName?: string | null): string {
  const a = firstName?.trim()?.[0] ?? '';
  const b = lastName?.trim()?.[0] ?? '';
  return (a + b).toUpperCase() || '؟';
}

export function fullName(firstName?: string | null, lastName?: string | null): string {
  return [firstName, lastName].filter(Boolean).join(' ') || 'غير معروف';
}

export function cx(...classes: Array<string | false | null | undefined>): string {
  return classes.filter(Boolean).join(' ');
}
