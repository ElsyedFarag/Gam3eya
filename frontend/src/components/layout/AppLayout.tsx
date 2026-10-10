import { useState } from 'react';
import { Navigate, Outlet, useLocation, Link } from 'react-router-dom';
import { PhoneCall } from 'lucide-react';
import { Sidebar } from './Sidebar';
import { Topbar } from './Topbar';
import { useAuthStore } from '../../store/authStore';
import { ErrorBoundary } from '../ui/ErrorBoundary';
import { useRealtimeNotifications } from '../../hooks/useRealtimeNotifications';

const pageTitles: Record<string, string> = {
  '/dashboard': 'نظرة عامة',
  '/groups': 'الجمعيات',
  '/installments/overdue': 'الأقساط المتأخرة',
  '/installments/upcoming': 'الأقساط القادمة',
  '/invitations': 'دعواتي',
  '/guarantees': 'الضمانات',
  '/cash-payment-requests': 'طلبات الدفع الكاش',
  '/notifications': 'الإشعارات',
  '/audit-logs': 'سجلات التدقيق',
  '/admin': 'لوحة تحكم الإدارة',
  '/admin/users': 'إدارة المستخدمين',
  '/admin/groups': 'كل الجمعيات',
  '/admin/analytics': 'التقارير والتحليلات',
  '/admin/import': 'استيراد جمعية من Excel',
  '/admin/feature-flags': 'الميزات (Feature Flags)',
  '/admin/support': 'تذاكر الدعم',
  '/support': 'الدعم الفني',
  '/verify-phone': 'توثيق رقم الهاتف',
  '/profile': 'الملف الشخصي',
  '/settings/security': 'الأمان',
  '/settings/subscription': 'الاشتراك',
};

export function ProtectedRoute() {
  const isAuthenticated = useAuthStore((s) => s.isAuthenticated);
  const location = useLocation();

  if (!isAuthenticated) {
    return <Navigate to="/login" replace state={{ from: location }} />;
  }

  return <Outlet />;
}

function PhoneVerificationBanner() {
  const user = useAuthStore((s) => s.user);
  const location = useLocation();

  if (!user || user.phoneNumberConfirmed || location.pathname === '/verify-phone') {
    return null;
  }

  return (
    <div className="mb-6 flex flex-wrap items-center justify-between gap-3 rounded-xl border border-gold-300 bg-gold-50 px-4 py-3 dark:border-gold-600/40 dark:bg-gold-600/10">
      <div className="flex min-w-0 items-center gap-2.5 text-sm text-nile-900 dark:text-sand-100">
        <PhoneCall className="size-4 shrink-0 text-gold-700" />
        <span className="min-w-0 break-words">رقم هاتفك لسه مش موثّق - وثّقه عشان توصلك إشعارات مهمة عبر واتساب/SMS.</span>
      </div>
      <Link
        to="/verify-phone"
        className="shrink-0 rounded-lg bg-gold-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-gold-700"
      >
        وثّق رقمك دلوقتي
      </Link>
    </div>
  );
}

export function AppLayout() {
  // Live notification pushes for the whole signed-in session (one socket).
  useRealtimeNotifications();
  const [mobileOpen, setMobileOpen] = useState(false);
  const location = useLocation();
  const title = pageTitles[location.pathname];

  return (
    <div className="flex min-h-screen bg-sand-50 dark:bg-nile-950">
      <Sidebar mobileOpen={mobileOpen} onCloseMobile={() => setMobileOpen(false)} />
      <div className="flex min-h-screen min-w-0 flex-1 flex-col">
        <Topbar onOpenMobile={() => setMobileOpen(true)} title={title} />
        <main className="min-w-0 flex-1 px-4 py-6 lg:px-8 lg:py-8">
          <PhoneVerificationBanner />
          {/* A crashing page shows a fallback here while the sidebar/topbar keep working; navigating elsewhere resets it. */}
          <ErrorBoundary scope="page" resetKeys={[location.pathname]}>
            <Outlet />
          </ErrorBoundary>
        </main>
      </div>
    </div>
  );
}
