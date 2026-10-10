import { useEffect, useRef, useState } from 'react';
import axios from 'axios';
import { useNavigate } from 'react-router-dom';
import { useQueryClient } from '@tanstack/react-query';
import toast from 'react-hot-toast';
import { Card, CardHeader, Badge } from '../components/ui/Card';
import { OpenTopUpsCard } from '../components/wallet/OpenTopUpsCard';
import { TopUpModal } from '../components/wallet/TopUpModal';
import { WalletSummary } from '../components/wallet/WalletSummary';
import { WithdrawalsCard } from '../components/wallet/WithdrawalsCard';
import { formatMoney } from '../components/wallet/walletFormat';
import { Button } from '../components/ui/Button';
import { Input, Select } from '../components/ui/Input';
import { Modal } from '../components/ui/Modal';
import { EmptyState, ErrorState, Pagination, Spinner } from '../components/ui/Feedback';
import { Table, type Column } from '../components/ui/Table';
import {
  fetchWalletTopUpStatus,
  pendingTopUp,
  useMyWallet,
  useMyWalletTransactions,
  useMyOpenTopUps,
  useMyWalletWithdrawals,
  useRequestWithdrawal,
} from '../hooks/useWallet';
import { useIdempotencyKey } from '../hooks/usePayments';
import { api, getErrorMessage } from '../lib/api';
import { formatDate } from '../lib/utils';
import type {
  WalletTransactionItem,
  WalletTransactionTypeValue,
  WithdrawalMethod,
} from '../lib/types';

const typeLabel: Record<WalletTransactionTypeValue, string> = {
  TopUp: 'شحن رصيد',
  Withdrawal: 'سحب',
  InstallmentPayment: 'دفع قسط',
  Refund: 'استرداد',
  PayoutCredit: 'صرف مستحق',
};

const typeTone: Record<WalletTransactionTypeValue, 'success' | 'danger' | 'neutral'> = {
  TopUp: 'success',
  Withdrawal: 'danger',
  InstallmentPayment: 'danger',
  Refund: 'success',
  PayoutCredit: 'success',
};

// Matches the fixed option set the backend enforces (WithdrawalMethod +
// RequestWalletWithdrawalCommandValidator) - a member can't submit a
// destination in a shape the chosen method doesn't expect.
const withdrawalMethodLabel: Record<WithdrawalMethod, string> = {
  PayPal: 'PayPal - باي بال',
  MobileWallet: 'فودافون كاش (أورنج كاش - محافظ البنوك، غيرها)',
  InstapayPhone: 'Instapay - انستاباي (رقم الهاتف)',
  InstapayLink: 'Instapay - انستاباي (رابط الدفع)',
};

const withdrawalDestinationPlaceholder: Record<WithdrawalMethod, string> = {
  PayPal: 'name@example.com',
  MobileWallet: '01xxxxxxxxx',
  InstapayPhone: '01xxxxxxxxx',
  InstapayLink: 'https://ipn.eg/S/...',
};

const withdrawalDestinationError: Record<WithdrawalMethod, string> = {
  PayPal: 'من فضلك أدخل بريد إلكتروني صحيح مرتبط بحساب PayPal',
  MobileWallet: 'من فضلك أدخل رقم هاتف مصري صحيح (11 رقم يبدأ بـ 010/011/012/015)',
  InstapayPhone: 'من فضلك أدخل رقم هاتف مصري صحيح (11 رقم يبدأ بـ 010/011/012/015)',
  InstapayLink: 'من فضلك أدخل رابط دفع Instapay صحيح (يبدأ بـ https://)',
};

// Mirrors RequestWalletWithdrawalCommandValidator's regexes so a bad
// destination is caught client-side before the round trip, not just
// after the server rejects it.
const egyptianPhoneRegex = /^(\+?20|0)?1[0125]\d{8}$/;
const emailRegex = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;

function isValidDestination(method: WithdrawalMethod, destination: string): boolean {
  const value = destination.trim();
  if (!value) return false;
  switch (method) {
    case 'PayPal':
      return emailRegex.test(value);
    case 'MobileWallet':
    case 'InstapayPhone':
      return egyptianPhoneRegex.test(value.replace(/\s/g, ''));
    case 'InstapayLink':
      try {
        const url = new URL(value);
        return url.protocol === 'http:' || url.protocol === 'https:';
      } catch {
        return false;
      }
  }
}

type TopUpCheck = 'idle' | 'checking' | 'completed' | 'failed' | 'timeout';

const TOP_UP_POLL_INTERVAL_MS = 2500;
const TOP_UP_POLL_TIMEOUT_MS = 90_000;

// Query keys Paymob may put on the return URL - any of them means "the
// browser just came back from checkout".
const PAYMOB_RETURN_PARAMS = ['hmac', 'merchant_order_id', 'special_reference', 'order', 'order_id', 'success'];

function sleep(ms: number) {
  return new Promise<void>((resolve) => setTimeout(resolve, ms));
}

export default function WalletPage() {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const startedVerificationRef = useRef(false);
  const mountedRef = useRef(true);
  const [topUpCheck, setTopUpCheck] = useState<TopUpCheck>('idle');

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
    };
  }, []);

  // Paymob bounces the browser back here after checkout. The wallet is
  // credited SERVER-side only - by Paymob's HMAC-verified webhook, or by the
  // HMAC-verified redirect fallback below (POST .../confirm-redirect) - and
  // nothing in this URL is trusted or used to change the balance. All this
  // page does is ask the backend what became of the top-up (a DB-backed,
  // owner-only status endpoint) until it is Completed/Failed, then reload
  // the balance from GET /wallet. Redirect-before-webhook is therefore just
  // a short "verifying" state, not a failure.
  useEffect(() => {
    if (startedVerificationRef.current) return;
    const params = new URLSearchParams(window.location.search);
    if (!PAYMOB_RETURN_PARAMS.some((key) => params.has(key))) return;
    startedVerificationRef.current = true;

    async function verifyTopUp() {
      setTopUpCheck('checking');

      const merchantOrderId = params.get('merchant_order_id') ?? params.get('special_reference');
      const transactionId = pendingTopUp.read();

      // Fallback delivery of the same signed result the webhook carries -
      // useful when the webhook is slow or never reaches the server. Its
      // outcome is irrelevant here (idempotent, and errors are fine): the
      // status polling below is what decides what the user sees.
      if (params.has('hmac')) {
        try {
          await api.post(`/payments/gateway/paymob/confirm-redirect?${params.toString()}`);
        } catch {
          /* the real webhook may still settle it */
        }
      }

      const ids = merchantOrderId ? { merchantOrderId } : transactionId ? { transactionId } : null;
      let outcome: TopUpCheck = 'timeout';

      if (ids) {
        const deadline = Date.now() + TOP_UP_POLL_TIMEOUT_MS;
        while (mountedRef.current && Date.now() < deadline) {
          try {
            const status = await fetchWalletTopUpStatus(ids);
            if (status.status === 'Completed') {
              outcome = 'completed';
              break;
            }
            if (status.status === 'Failed') {
              outcome = 'failed';
              break;
            }
          } catch (error) {
            // 404 = not this user's top-up / unknown id: polling can't help.
            if (axios.isAxiosError(error) && error.response?.status === 404) break;
            // anything else (network blip, cold-starting host): keep trying
          }
          await sleep(TOP_UP_POLL_INTERVAL_MS);
        }
      }

      if (!mountedRef.current) return;

      if (outcome === 'completed' || outcome === 'failed') {
        pendingTopUp.clear();
      }

      // Backend is the source of truth: reload the balance + history from
      // GET /wallet (the ['wallet','me'] prefix covers both queries).
      await queryClient.invalidateQueries({ queryKey: ['wallet', 'me'] });

      if (!mountedRef.current) return;

      if (outcome === 'completed') {
        toast.success('تم شحن المحفظة بنجاح');
      } else if (outcome === 'failed') {
        toast.error('لم تكتمل عملية الشحن');
      }

      setTopUpCheck(outcome);
      // Drop Paymob's query string so a refresh doesn't start this again.
      navigate('/wallet', { replace: true });
    }

    void verifyTopUp();
  }, [navigate, queryClient]);

  const {
    data: wallet,
    isLoading: walletLoading,
    isError: walletIsError,
    error: walletError,
    refetch: refetchWallet,
  } = useMyWallet();
  const { data: withdrawals } = useMyWalletWithdrawals();
  const { data: openTopUps } = useMyOpenTopUps();
  const [pageNumber, setPageNumber] = useState(1);
  const { data: transactions, isLoading, isError, error, refetch } = useMyWalletTransactions(pageNumber);
  const [topUpOpen, setTopUpOpen] = useState(false);
  const [withdrawOpen, setWithdrawOpen] = useState(false);

  const columns: Column<WalletTransactionItem>[] = [
    {
      header: 'العملية',
      cell: (t) => (
        <div>
          <p className="font-medium text-nile-950 dark:text-sand-50">{typeLabel[t.type]}</p>
          <p className="text-xs text-nile-700/50 dark:text-sand-200/50">{t.description}</p>
        </div>
      ),
    },
    {
      header: 'القيمة',
      cell: (t) => (
        <Badge tone={typeTone[t.type]}>
          {t.amount > 0 ? '+' : ''}
          {formatMoney(t.amount)}
        </Badge>
      ),
    },
    { header: 'الرصيد بعدها', cell: (t) => formatMoney(t.balanceAfter) },
    { header: 'التاريخ', cell: (t) => formatDate(t.createdAt) },
  ];

  return (
    <div className="space-y-6">
      {topUpCheck === 'checking' && (
        <div className="flex items-center gap-3 rounded-xl border border-gold-300 bg-gold-50 px-4 py-3 text-sm text-nile-900 dark:border-gold-600/40 dark:bg-gold-600/10 dark:text-sand-100">
          <span className="size-4 shrink-0 animate-spin rounded-full border-2 border-current border-t-transparent" />
          <span>جاري التحقق من عملية الشحن... الرصيد هيتحدث تلقائيًا أول ما بوابة الدفع تأكد الدفع.</span>
        </div>
      )}
      {topUpCheck === 'timeout' && (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-gold-300 bg-gold-50 px-4 py-3 text-sm text-nile-900 dark:border-gold-600/40 dark:bg-gold-600/10 dark:text-sand-100">
          <span>لسه مستنيين تأكيد الدفع من بوابة الدفع. لو تم الخصم هيتضاف الرصيد تلقائيًا خلال دقائق، ولو اخترت فوري فالرصيد بيتضاف بعد ما تدفع الكود في الفرع.</span>
          <Button
            variant="outline"
            onClick={() => queryClient.invalidateQueries({ queryKey: ['wallet', 'me'] })}
          >
            تحديث الرصيد
          </Button>
        </div>
      )}
      {topUpCheck === 'failed' && (
        <div className="rounded-xl border border-red-300 bg-red-50 px-4 py-3 text-sm text-red-800 dark:border-red-500/40 dark:bg-red-500/10 dark:text-red-200">
          لم تكتمل عملية الشحن ولم يتم إضافة أي مبلغ لرصيدك. تقدر تحاول تاني.
        </div>
      )}

      <WalletSummary
        wallet={wallet}
        loading={walletLoading}
        errorMessage={walletIsError ? getErrorMessage(walletError) : undefined}
        onRetry={refetchWallet}
        onTopUp={() => setTopUpOpen(true)}
        onWithdraw={() => setWithdrawOpen(true)}
      />

      <OpenTopUpsCard items={openTopUps ?? []} />

      <WithdrawalsCard items={withdrawals ?? []} />

      <Card>
        <CardHeader title="سجل العمليات" />
        {isLoading ? (
          <Spinner />
        ) : isError ? (
          <ErrorState message={getErrorMessage(error)} onRetry={refetch} />
        ) : !transactions || transactions.items.length === 0 ? (
          <EmptyState title="لا توجد عمليات بعد" description="هتظهر هنا كل عمليات الشحن والسحب والدفع من محفظتك." />
        ) : (
          <>
            <Table columns={columns} rows={transactions.items} keyExtractor={(t) => t.id} />
            <Pagination
              pageNumber={transactions.pageNumber}
              totalPages={transactions.totalPages}
              totalCount={transactions.totalCount}
              pageSize={transactions.pageSize}
              onPageChange={setPageNumber}
            />
          </>
        )}
      </Card>

      {topUpOpen && <TopUpModal onClose={() => setTopUpOpen(false)} />}
      {withdrawOpen && (
        <WithdrawModal
          balance={wallet?.balance ?? 0}
          reserved={wallet?.reservedBalance ?? 0}
          onClose={() => setWithdrawOpen(false)}
        />
      )}
    </div>
  );
}

function WithdrawModal({ balance, reserved, onClose }: { balance: number; reserved: number; onClose: () => void }) {
  const [amount, setAmount] = useState('');
  const [method, setMethod] = useState<WithdrawalMethod>('MobileWallet');
  const [destination, setDestination] = useState('');
  const requestWithdrawal = useRequestWithdrawal();
  const idempotencyKey = useIdempotencyKey(`${amount}|${method}|${destination}`);

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    const value = Number(amount);
    if (!value || value <= 0) {
      toast.error('من فضلك أدخل قيمة صحيحة');
      return;
    }
    if (!isValidDestination(method, destination)) {
      toast.error(withdrawalDestinationError[method]);
      return;
    }

    requestWithdrawal.mutate(
      { amount: value, method, destination: destination.trim(), idempotencyKey },
      {
        onSuccess: () => {
          toast.success('تم إرسال طلب السحب');
          onClose();
        },
        onError: (err) => toast.error(getErrorMessage(err)),
      },
    );
  }

  return (
    <Modal open onClose={onClose} title="طلب سحب رصيد">
      <form onSubmit={handleSubmit} className="space-y-4">
        <Input
          label="القيمة"
          type="number"
          min={1}
          max={balance}
          value={amount}
          onChange={(e) => setAmount(e.target.value)}
          hint={`الرصيد المتاح: ${formatMoney(balance)}${reserved > 0 ? ` (المحجوز ${formatMoney(reserved)} لطلبات قيد المراجعة)` : ''}`}
          required
        />
        <Select
          label="وسيلة السحب"
          value={method}
          onChange={(e) => {
            // A method switch invalidates whatever was typed for the old
            // one's shape (an email is never a valid phone number, etc.) -
            // clearing it here avoids silently submitting a stale value.
            setMethod(e.target.value as WithdrawalMethod);
            setDestination('');
          }}
          required
        >
          {(Object.keys(withdrawalMethodLabel) as WithdrawalMethod[]).map((value) => (
            <option key={value} value={value}>
              {withdrawalMethodLabel[value]}
            </option>
          ))}
        </Select>
        <Input
          label="بيانات الاستلام"
          value={destination}
          onChange={(e) => setDestination(e.target.value)}
          placeholder={withdrawalDestinationPlaceholder[method]}
          required
        />
        <Button type="submit" className="w-full" loading={requestWithdrawal.isPending}>
          إرسال طلب السحب
        </Button>
      </form>
    </Modal>
  );
}
