import type { WithdrawalMethod } from '../../lib/types';

export function formatMoney(value: number): string {
  return value.toLocaleString('ar-EG', { maximumFractionDigits: 2 });
}

export const withdrawalMethodShortLabel: Record<WithdrawalMethod, string> = {
  PayPal: 'PayPal',
  MobileWallet: 'محفظة موبايل',
  InstapayPhone: 'Instapay (هاتف)',
  InstapayLink: 'Instapay (رابط)',
};

/**
 * A payout destination is the member's own data, but it's still shown
 * partially hidden in a list (shoulder-surfing, screenshots): an email keeps
 * its first letter + domain, a phone number its last 4 digits, a link its host.
 */
export function maskDestination(method: WithdrawalMethod, destination: string): string {
  const value = destination.trim();
  if (!value) return '';

  if (method === 'PayPal') {
    const [name, domain] = value.split('@');
    return domain ? `${name.slice(0, 1)}•••@${domain}` : '••••';
  }

  if (method === 'InstapayLink') {
    try {
      return `${new URL(value).host}/…`;
    } catch {
      return 'رابط دفع';
    }
  }

  return value.length > 4 ? `•••• ${value.slice(-4)}` : '••••';
}

/**
 * Same rule as the server's InstaPayReference.Normalize: ignore spaces/dashes,
 * upper-case, then 6-40 ASCII letters/digits. Returns null when it isn't valid -
 * only used to give instant feedback, the server checks again.
 */
export function normalizeInstaPayReference(raw: string): string | null {
  const cleaned = raw.replace(/[\s-]/g, '').toUpperCase();
  return /^[A-Z0-9]{6,40}$/.test(cleaned) ? cleaned : null;
}

/**
 * Same rule as the server's EgyptianMobileNumber.Normalize: 010 / 011 / 012 / 015 + 8 digits;
 * +20 / 0020 prefixes and Arabic-Indic digits are accepted. null when it isn't valid - used for
 * instant feedback only, the server validates again.
 */
export function normalizeEgyptianMobile(raw: string): string | null {
  let digits = raw
    .replace(/[٠-٩]/g, (d) => String(d.charCodeAt(0) - 0x0660))
    .replace(/\D/g, '');
  if (digits.startsWith('0020')) digits = `0${digits.slice(4)}`;
  else if (digits.startsWith('20') && digits.length === 12) digits = `0${digits.slice(2)}`;
  return /^01[0125]\d{8}$/.test(digits) ? digits : null;
}

/** "01••••••678" - enough to recognise the number, not enough to expose it. */
export function maskMobile(normalized: string): string {
  return `${normalized.slice(0, 2)}••••••${normalized.slice(-3)}`;
}
