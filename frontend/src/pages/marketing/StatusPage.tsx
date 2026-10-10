import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { AlertTriangle, CheckCircle2, RefreshCw, XCircle } from 'lucide-react';
import { api } from '../../lib/api';
import { formatDateTime } from '../../lib/utils';
import type { ApiResponse } from '../../lib/types';

type State = 'operational' | 'degraded' | 'outage';

interface StatusComponent {
  id: string;
  name: string;
  status: State;
}

interface StatusSnapshot {
  overall: State;
  components: StatusComponent[];
  checkedAt: string;
}

const stateText: Record<State, string> = {
  operational: 'تعمل بشكل طبيعي',
  degraded: 'أداء متأثر',
  outage: 'متوقفة',
};

const overallText: Record<State, { title: string; hint: string }> = {
  operational: { title: 'كل الخدمات تعمل بشكل طبيعي', hint: 'لا توجد أي مشاكل معروفة حاليًا.' },
  degraded: {
    title: 'بعض الخدمات متأثرة',
    hint: 'بقية المنصة تعمل. لو دفعت وما ظهرتش دفعتك، ما تدفعش تاني - هنراجعها تلقائيًا.',
  },
  outage: { title: 'نواجه عطلًا في الخدمة', hint: 'فريقنا يعمل على الحل. أموالك وبياناتك محفوظة.' },
};

const stateStyle: Record<State, { text: string; bg: string }> = {
  operational: { text: 'text-success-700', bg: 'bg-success-50' },
  degraded: { text: 'text-warning-700', bg: 'bg-warning-50' },
  outage: { text: 'text-danger-600', bg: 'bg-danger-50' },
};

function StateIcon({ state, className }: { state: State; className?: string }) {
  if (state === 'operational') return <CheckCircle2 className={className} />;
  if (state === 'degraded') return <AlertTriangle className={className} />;
  return <XCircle className={className} />;
}

/**
 * Public, no-login status page. It is served by the same app it reports on,
 * so when the whole backend is unreachable it says so itself (the query
 * fails -> "can't reach the server" state) - which is itself accurate. For
 * a page that survives a full outage, point an external uptime monitor at
 * /health/live (see INCIDENT_RUNBOOK.md).
 */
export default function StatusPage() {
  const { data, isError, isFetching, dataUpdatedAt, refetch } = useQuery({
    queryKey: ['public-status'],
    queryFn: async () => {
      const { data } = await api.get<ApiResponse<StatusSnapshot>>('/status', { timeout: 10_000 });
      return data.data;
    },
    refetchInterval: 60_000,
    retry: 1,
  });

  const unreachable = isError && !data;
  const overall: State = unreachable ? 'outage' : (data?.overall ?? 'operational');
  const style = stateStyle[overall];
  const text = unreachable
    ? { title: 'لا نستطيع الوصول للخادم', hint: 'قد يكون هناك عطل، أو مشكلة في اتصالك بالإنترنت. جرّب التحديث بعد قليل.' }
    : overallText[overall];

  return (
    <div className="min-h-screen bg-sand-50 px-4 py-10 dark:bg-nile-950">
      <div className="mx-auto max-w-xl space-y-6">
        <header className="flex items-center justify-between">
          <h1 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">حالة خدمات جمعية</h1>
          <Link to="/" className="text-sm font-medium text-nile-700 underline dark:text-sand-200">
            الرئيسية
          </Link>
        </header>

        {!data && !isError ? (
          <p className="text-sm text-nile-700/70 dark:text-sand-200/70">جاري التحقق...</p>
        ) : (
          <>
            <section
              role="status"
              aria-live="polite"
              className={`flex items-start gap-3 rounded-2xl p-5 ${style.bg} ${style.text}`}
            >
              <StateIcon state={overall} className="mt-0.5 size-6 shrink-0" />
              <div>
                <p className="text-lg font-bold">{text.title}</p>
                <p className="mt-1 text-sm opacity-90">{text.hint}</p>
              </div>
            </section>

            {data && (
              <ul className="divide-y divide-nile-100 rounded-2xl border border-nile-100 bg-white dark:divide-nile-700 dark:border-nile-700 dark:bg-nile-900">
                {data.components.map((c) => (
                  <li key={c.id} className="flex items-center justify-between gap-3 px-4 py-3">
                    <span className="text-sm font-medium text-nile-950 dark:text-sand-50">{c.name}</span>
                    <span className={`flex items-center gap-1.5 text-sm font-semibold ${stateStyle[c.status].text}`}>
                      <StateIcon state={c.status} className="size-4" />
                      {stateText[c.status]}
                    </span>
                  </li>
                ))}
              </ul>
            )}
          </>
        )}

        <footer className="flex items-center justify-between text-xs text-nile-700/70 dark:text-sand-200/70">
          <span>
            {dataUpdatedAt ? `آخر تحديث: ${formatDateTime(new Date(dataUpdatedAt).toISOString())}` : ''}
          </span>
          <button
            type="button"
            onClick={() => void refetch()}
            disabled={isFetching}
            className="inline-flex items-center gap-1 font-medium underline disabled:opacity-50"
          >
            <RefreshCw className={`size-3.5 ${isFetching ? 'animate-spin' : ''}`} /> تحديث
          </button>
        </footer>
      </div>
    </div>
  );
}
