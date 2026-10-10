import { Component, type ErrorInfo, type ReactNode } from 'react';
import { AlertTriangle, Home, RefreshCw } from 'lucide-react';
import { Button } from './Button';
import { isStaleBundleError, reportClientError } from '../../lib/errorReporting';

type Scope = 'app' | 'page';

interface ErrorBoundaryProps {
  children: ReactNode;
  /**
   * 'app'  - last line of defence around the whole tree: full-screen fallback
   *          that doesn't rely on the router, layout or any provider.
   * 'page' - wraps a route's content inside the layout: the sidebar/topbar stay
   *          usable and the boundary resets itself when `resetKeys` change.
   */
  scope?: Scope;
  /** When any of these change (e.g. the pathname) a shown error is cleared. */
  resetKeys?: readonly unknown[];
  onError?: (error: Error, info: ErrorInfo) => void;
}

interface ErrorBoundaryState {
  error: Error | null;
}

function keysChanged(a: readonly unknown[] = [], b: readonly unknown[] = []) {
  return a.length !== b.length || a.some((item, i) => !Object.is(item, b[i]));
}

/**
 * React only supports error boundaries as class components. Catches errors
 * thrown while rendering (or in lifecycle methods) of anything below it; it
 * does NOT catch event-handler, timer or promise errors - see
 * registerGlobalErrorHandlers for those.
 */
export class ErrorBoundary extends Component<ErrorBoundaryProps, ErrorBoundaryState> {
  state: ErrorBoundaryState = { error: null };

  static getDerivedStateFromError(error: unknown): ErrorBoundaryState {
    return { error: error instanceof Error ? error : new Error(String(error)) };
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    reportClientError(error, { componentStack: info.componentStack, source: `ErrorBoundary:${this.props.scope ?? 'page'}` });
    this.props.onError?.(error, info);
  }

  componentDidUpdate(prevProps: ErrorBoundaryProps) {
    if (this.state.error && keysChanged(prevProps.resetKeys, this.props.resetKeys)) {
      this.reset();
    }
  }

  reset = () => this.setState({ error: null });

  render() {
    const { error } = this.state;
    if (!error) return this.props.children;

    return <ErrorFallback error={error} scope={this.props.scope ?? 'page'} onRetry={this.reset} />;
  }
}

function ErrorFallback({ error, scope, onRetry }: { error: Error; scope: Scope; onRetry: () => void }) {
  const stale = isStaleBundleError(error);

  const title = stale ? 'في نسخة جديدة من التطبيق' : 'حصلت مشكلة غير متوقعة';
  const description = stale
    ? 'اتحدّث التطبيق من ساعة ما فتحت الصفحة. حدّث الصفحة عشان تكمّل على أحدث نسخة.'
    : 'حصل خطأ أثناء عرض الصفحة. بياناتك ورصيدك في أمان - ممكن تعيد المحاولة أو تحدّث الصفحة.';

  const content = (
    <div role="alert" className="flex max-w-md flex-col items-center gap-4 text-center">
      <div className="rounded-full bg-danger-100 p-4 dark:bg-danger-600/20">
        <AlertTriangle className="size-7 text-danger-600 dark:text-danger-100" />
      </div>
      <div className="space-y-1.5">
        <h2 className="font-display text-lg font-bold text-nile-950 dark:text-sand-50">{title}</h2>
        <p className="text-sm text-nile-700/80 dark:text-sand-200/80">{description}</p>
      </div>

      {!stale && (
        <p className="rounded-lg bg-gold-50 px-3 py-2 text-xs text-nile-900 dark:bg-gold-600/10 dark:text-sand-100">
          لو كنت في نص عملية دفع أو شحن، راجع رصيدك وسجل العمليات قبل ما تعيد المحاولة عشان ما تتكررش.
        </p>
      )}

      <div className="flex flex-wrap items-center justify-center gap-2">
        {!stale && (
          <Button variant="outline" icon={<RefreshCw className="size-3.5" />} onClick={onRetry}>
            إعادة المحاولة
          </Button>
        )}
        <Button icon={<RefreshCw className="size-3.5" />} onClick={() => window.location.reload()}>
          تحديث الصفحة
        </Button>
        {/* A plain navigation, not <Link>: at 'app' scope the router itself may be what broke. */}
        <Button variant="ghost" icon={<Home className="size-3.5" />} onClick={() => window.location.assign('/dashboard')}>
          الرئيسية
        </Button>
      </div>

      {import.meta.env.DEV && (
        <details dir="ltr" className="w-full rounded-lg border border-nile-200 p-3 text-left text-xs dark:border-nile-700">
          <summary className="cursor-pointer font-medium">Error details (dev only)</summary>
          <pre className="mt-2 max-h-64 overflow-auto whitespace-pre-wrap break-words text-danger-600 dark:text-danger-100">
            {error.message}
            {'\n\n'}
            {error.stack}
          </pre>
        </details>
      )}
    </div>
  );

  if (scope === 'app') {
    return (
      <div dir="rtl" className="flex min-h-screen items-center justify-center bg-sand-50 p-6 dark:bg-nile-950">
        {content}
      </div>
    );
  }

  return <div className="flex justify-center py-16">{content}</div>;
}
