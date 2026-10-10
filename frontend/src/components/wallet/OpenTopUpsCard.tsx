import { Link } from 'react-router-dom';
import { Badge, Card, CardHeader } from '../ui/Card';
import { formatDate } from '../../lib/utils';
import type { OpenTopUpListItem } from '../../lib/types';
import { formatMoney } from './walletFormat';

const methodLabel: Record<OpenTopUpListItem['method'], string> = {
  InstaPay: 'إنستاباي',
  MobileWallet: 'محفظة موبايل',
  Fawry: 'فوري',
};

const methodPath: Record<OpenTopUpListItem['method'], string> = {
  InstaPay: '/wallet/instapay',
  MobileWallet: '/wallet/mobile-wallet',
  Fawry: '/wallet/fawry',
};

const stageLabel: Record<string, { text: string; tone: 'warning' | 'info' }> = {
  AwaitingTransfer: { text: 'بانتظار التحويل', tone: 'info' },
  UnderReview: { text: 'جاري المراجعة', tone: 'warning' },
  AwaitingStart: { text: 'لم يكتمل', tone: 'info' },
  Starting: { text: 'جاري البدء', tone: 'warning' },
  AwaitingPayment: { text: 'بانتظار الدفع', tone: 'warning' },
};

/** Top-ups with their own in-app screen that are still open - so leaving a screen never loses a request. */
export function OpenTopUpsCard({ items }: { items: OpenTopUpListItem[] }) {
  if (items.length === 0) return null;

  return (
    <Card>
      <CardHeader title="طلبات شحن معلّقة" subtitle="طلبات لسه ما اتكملتش أو بانتظار الدفع/المراجعة." />
      <ul className="divide-y divide-nile-100 dark:divide-nile-800">
        {items.map((item) => {
          const stage = stageLabel[item.stage] ?? { text: item.stage, tone: 'info' as const };
          return (
            <li key={item.transactionId} className="flex items-center justify-between gap-3 px-5 py-3">
              <div>
                <p className="font-semibold text-nile-950 dark:text-sand-50">
                  {formatMoney(item.amount)} جنيه <span className="text-xs font-normal text-nile-700/60 dark:text-sand-200/60">· {methodLabel[item.method]}</span>
                </p>
                <p className="text-xs text-nile-700/60 dark:text-sand-200/60">{formatDate(item.createdAt)}</p>
              </div>
              <div className="flex items-center gap-3">
                <Badge tone={stage.tone}>{stage.text}</Badge>
                <Link
                  to={`${methodPath[item.method]}/${item.transactionId}`}
                  className="text-sm font-medium text-nile-700 hover:underline dark:text-gold-600"
                >
                  {item.stage === 'UnderReview' || item.stage === 'AwaitingPayment' ? 'عرض' : 'كمّل'}
                </Link>
              </div>
            </li>
          );
        })}
      </ul>
    </Card>
  );
}
