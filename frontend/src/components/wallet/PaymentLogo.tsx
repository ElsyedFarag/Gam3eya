import { useState } from 'react';

/**
 * Brand logos are trademarks, so none are bundled: drop the official files
 * you are licensed to use into `public/payment-logos/<id>.svg` (or `.png`).
 * Until a file exists - or if it fails to load - a neutral text badge in the
 * brand's colours is shown instead, so the screen always looks intentional.
 */
export type PaymentLogoId =
  | 'visa'
  | 'mastercard'
  | 'meeza'
  | 'vodafone-cash'
  | 'orange-cash'
  | 'etisalat-cash'
  | 'instapay'
  | 'fawry';

const FALLBACK: Record<PaymentLogoId, { label: string; background: string; color: string; italic?: boolean }> = {
  visa: { label: 'VISA', background: '#ffffff', color: '#1a1f71', italic: true },
  mastercard: { label: 'Mastercard', background: '#ffffff', color: '#eb001b' },
  meeza: { label: 'ميزة', background: '#ffffff', color: '#0a7d3e' },
  'vodafone-cash': { label: 'فودافون كاش', background: '#e60000', color: '#ffffff' },
  'orange-cash': { label: 'أورنج كاش', background: '#ff7900', color: '#ffffff' },
  'etisalat-cash': { label: 'اتصالات كاش', background: '#e8f5e9', color: '#2e7d32' },
  instapay: { label: 'InstaPay', background: '#ffffff', color: '#5b2a86', italic: true },
  fawry: { label: 'فوري', background: '#ffd400', color: '#00447c' },
};

const EXTENSIONS = ['svg', 'png'] as const;

export function PaymentLogo({ id, label }: { id: PaymentLogoId; label: string }) {
  const [extensionIndex, setExtensionIndex] = useState(0);
  const [loaded, setLoaded] = useState(false);
  const fallback = FALLBACK[id];
  const exhausted = extensionIndex >= EXTENSIONS.length;

  return (
    <>
      {(!loaded || exhausted) && (
        <span
          className="inline-flex h-8 items-center rounded-md border border-black/5 px-2.5 text-xs font-extrabold"
          style={{ backgroundColor: fallback.background, color: fallback.color, fontStyle: fallback.italic ? 'italic' : undefined }}
        >
          {fallback.label}
        </span>
      )}
      {!exhausted && (
        <img
          key={extensionIndex}
          src={`/payment-logos/${id}.${EXTENSIONS[extensionIndex]}`}
          alt={label}
          onLoad={() => setLoaded(true)}
          onError={() => setExtensionIndex((i) => i + 1)}
          // Kept in the DOM (just hidden) while loading so the browser
          // actually fetches it and tells us via onLoad/onError.
          className={loaded ? 'h-8 w-auto object-contain' : 'hidden'}
        />
      )}
    </>
  );
}
