import { CheckCircle2, XCircle } from 'lucide-react';
import { Card } from '../ui/Card';
import { Button } from '../ui/Button';
import { cx } from '../../lib/utils';
import { formatMoney } from './walletFormat';

interface TopUpResultCardProps {
  kind: 'Completed' | 'Failed';
  amount: number;
  reason?: string | null;
  onBack: () => void;
}

/** Final state of an in-app top-up - what the backend reports, never something this page decided. */
export function TopUpResultCard({ kind, amount, reason, onBack }: TopUpResultCardProps) {
  const ok = kind === 'Completed';
  const Icon = ok ? CheckCircle2 : XCircle;

  return (
    <Card className="space-y-4 p-6 text-center">
      <span
        className={cx(
          'mx-auto flex size-14 items-center justify-center rounded-full',
          ok ? 'bg-success-100 text-success-600 dark:bg-success-600/20' : 'bg-danger-100 text-danger-600 dark:bg-danger-600/20',
        )}
      >
        <Icon className="size-7" />
      </span>
      <div className="space-y-1.5">
        <h2 className="font-display text-lg font-bold text-nile-950 dark:text-sand-50">
          {ok ? 'تم شحن المحفظة بنجاح' : 'لم تكتمل عملية الشحن'}
        </h2>
        <p className="text-sm text-nile-700/80 dark:text-sand-200/80">
          {ok
            ? `اتضاف ${formatMoney(amount)} جنيه لرصيدك.`
            : (reason ?? 'لم يتم الدفع أو انتهت مهلة الطلب، ولم يتم إضافة أي مبلغ لرصيدك. تقدر تبدأ طلب جديد.')}
        </p>
      </div>
      <Button variant="outline" onClick={onBack}>
        الرجوع للمحفظة
      </Button>
    </Card>
  );
}
