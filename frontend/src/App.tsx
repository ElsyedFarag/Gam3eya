import { useEffect } from 'react';
import { Navigate, Route, Routes, useNavigate } from 'react-router-dom';
import { setOnAuthExpired } from './lib/api';
import { useAuthStore } from './store/authStore';
import { useTermsStatus } from './hooks/useAuth';

import { ProtectedRoute, AppLayout } from './components/layout/AppLayout';
import { TermsGateModal } from './components/layout/TermsGateModal';
import { AnalyticsConsentBanner } from './components/layout/AnalyticsConsentBanner';
import { usePageViewTracking } from './hooks/usePageViewTracking';

import LoginPage from './pages/auth/LoginPage';
import RegisterPage from './pages/auth/RegisterPage';
import ForgotPasswordPage from './pages/auth/ForgotPasswordPage';
import ResetPasswordPage from './pages/auth/ResetPasswordPage';
import ConfirmEmailPage from './pages/auth/ConfirmEmailPage';
import TermsPage from './pages/legal/TermsPage';
import LandingPage from './pages/marketing/LandingPage';
import GatewayPaymentResultPage from './pages/payments/GatewayPaymentResultPage';
import SubscriptionCheckoutResultPage from './pages/subscriptions/SubscriptionCheckoutResultPage';

import DashboardPage from './pages/DashboardPage';
import GroupsListPage from './pages/groups/GroupsListPage';
import GroupDetailsPage from './pages/groups/GroupDetailsPage';
import OverdueInstallmentsPage from './pages/installments/OverdueInstallmentsPage';
import UpcomingInstallmentsPage from './pages/installments/UpcomingInstallmentsPage';
import MyInvitationsPage from './pages/invitations/MyInvitationsPage';
import MyGuaranteesPage from './pages/guarantees/MyGuaranteesPage';
import MyCashPaymentRequestsPage from './pages/cash-payments/MyCashPaymentRequestsPage';
import NotificationsPage from './pages/notifications/NotificationsPage';
import AuditLogsPage from './pages/audit/AuditLogsPage';
import AdminDashboardPage from './pages/admin/AdminDashboardPage';
import AdminUsersPage from './pages/admin/AdminUsersPage';
import AdminKycPage from './pages/admin/AdminKycPage';
import AdminInstaPayTopUpsPage from './pages/admin/AdminInstaPayTopUpsPage';
import AdminWalletWithdrawalsPage from './pages/admin/AdminWalletWithdrawalsPage';
import FawryTopUpPage from './pages/FawryTopUpPage';
import InstaPayTopUpPage from './pages/InstaPayTopUpPage';
import MobileWalletTopUpPage from './pages/MobileWalletTopUpPage';
import WalletPage from './pages/WalletPage';
import AdminUserDetailPage from './pages/admin/AdminUserDetailPage';
import AdminGroupsPage from './pages/admin/AdminGroupsPage';
import AdminSupportTicketsPage from './pages/admin/AdminSupportTicketsPage';
import SupportTicketsPage from './pages/support/SupportTicketsPage';
import SupportTicketDetailPage from './pages/support/SupportTicketDetailPage';
import AdminSubscriptionsPage from './pages/admin/AdminSubscriptionsPage';
import AdminFeatureFlagsPage from './pages/admin/AdminFeatureFlagsPage';
import AdminAnalyticsPage from './pages/admin/AdminAnalyticsPage';
import AdminGroupImportPage from './pages/admin/AdminGroupImportPage';
import AdminStaffPage from './pages/admin/AdminStaffPage';
import { RequirePermission } from './components/layout/RequirePermission';
import { P } from './lib/permissions';
import StatusPage from './pages/marketing/StatusPage';
import VerifyPhonePage from './pages/auth/VerifyPhonePage';
import SecuritySettingsPage from './pages/settings/SecuritySettingsPage';
import SubscriptionPage from './pages/settings/SubscriptionPage';
import ProfilePage from './pages/settings/ProfilePage';
import NotFoundPage from './pages/NotFoundPage';

export default function App() {
  const navigate = useNavigate();
  usePageViewTracking();
  const clearSession = useAuthStore((s) => s.clearSession);
  const isAuthenticated = useAuthStore((s) => s.isAuthenticated);
  const requiresTermsAcceptance = useAuthStore((s) => s.requiresTermsAcceptance);
  const setRequiresTermsAcceptance = useAuthStore((s) => s.setRequiresTermsAcceptance);

  useEffect(() => {
    setOnAuthExpired(() => {
      clearSession();
      navigate('/login', { replace: true });
    });
  }, [clearSession, navigate]);

  // Covers a session that was already open when CurrentTermsVersion got
  // bumped server-side - /auth/login's RequiresTermsAcceptance flag only
  // fires at the moment of signing in, so a token issued before the bump
  // needs this separate check once on boot to catch up.
  const { data: termsStatus } = useTermsStatus(isAuthenticated);
  useEffect(() => {
    if (termsStatus?.requiresAcceptance) {
      setRequiresTermsAcceptance(true);
    }
  }, [termsStatus, setRequiresTermsAcceptance]);

  // See pwa.tsx: the service worker's notificationclick handler
  // (public/push-notifications.js) can focus this tab but can't
  // navigate it directly, so it posts a message that pwa.tsx turns into
  // this event instead.
  useEffect(() => {
    function handlePushNavigate(event: Event) {
      const url = (event as CustomEvent<string>).detail;
      if (typeof url === 'string') {
        navigate(url);
      }
    }

    window.addEventListener('push-navigate', handlePushNavigate);
    return () => window.removeEventListener('push-navigate', handlePushNavigate);
  }, [navigate]);

  return (
    <>
      <Routes>
        <Route path="/" element={<LandingPage />} />
        <Route path="/login" element={<LoginPage />} />
        <Route path="/register" element={<RegisterPage />} />
        <Route path="/forgot-password" element={<ForgotPasswordPage />} />
        <Route path="/reset-password" element={<ResetPasswordPage />} />
        <Route path="/confirm-email" element={<ConfirmEmailPage />} />
        <Route path="/terms" element={<TermsPage />} />
        <Route path="/status" element={<StatusPage />} />
        <Route path="/payments/gateway/result" element={<GatewayPaymentResultPage />} />
        {/*
          Alias for the same page: Paymob:RedirectionUrl in the backend's
          appsettings (see SECRETS.md) is configured to
          "{FrontendBaseUrl}/payments/callback", a path this router never
          actually defined - discovered while reviewing this exact
          redirect flow. Without this alias, a customer completing a
          Paymob-hosted checkout would land on this SPA's unmatched-route
          fallback instead of GatewayPaymentResultPage, silently breaking
          the redirect-confirmation effect described in that component's
          doc comment (the payment itself would still complete via the
          separate async webhook, but the customer would see nothing
          confirming it). Kept as an alias rather than changing
          RedirectionUrl itself, since that also lives in Paymob's own
          dashboard config for a live integration - safer to make the
          frontend accept the URL already configured than to require a
          coordinated change on Paymob's side too.
        */}
        <Route path="/payments/callback" element={<GatewayPaymentResultPage />} />
        <Route path="/subscriptions/checkout/result" element={<SubscriptionCheckoutResultPage />} />

        <Route element={<ProtectedRoute />}>
          <Route element={<AppLayout />}>
            <Route path="/dashboard" element={<DashboardPage />} />
            <Route path="/groups" element={<GroupsListPage />} />
            <Route path="/support" element={<SupportTicketsPage />} />
            <Route path="/support/tickets/:id" element={<SupportTicketDetailPage />} />
            <Route path="/groups/:id" element={<GroupDetailsPage />} />
            <Route path="/installments/overdue" element={<OverdueInstallmentsPage />} />
            <Route path="/installments/upcoming" element={<UpcomingInstallmentsPage />} />
            <Route path="/invitations" element={<MyInvitationsPage />} />
            <Route path="/guarantees" element={<MyGuaranteesPage />} />
            <Route path="/cash-payment-requests" element={<MyCashPaymentRequestsPage />} />
            <Route path="/wallet" element={<WalletPage />} />
            <Route path="/wallet/instapay/:id" element={<InstaPayTopUpPage />} />
            <Route path="/wallet/mobile-wallet/:id" element={<MobileWalletTopUpPage />} />
            <Route path="/wallet/fawry/:id" element={<FawryTopUpPage />} />
            <Route path="/notifications" element={<NotificationsPage />} />
            {/*
              Back-office. Each group is guarded by the permission its API calls need (RequirePermission),
              so a Finance account that types /admin/kyc sees "no access" instead of a page of 403s.
              Cosmetic only: the API enforces the same permissions on every request.
            */}
            <Route element={<RequirePermission permission={P.AuditView} />}>
              <Route path="/audit-logs" element={<AuditLogsPage />} />
            </Route>
            <Route element={<RequirePermission permission={P.DashboardView} />}>
              <Route path="/admin" element={<AdminDashboardPage />} />
            </Route>
            <Route element={<RequirePermission permission={P.StaffManage} />}>
              <Route path="/admin/staff" element={<AdminStaffPage />} />
            </Route>
            <Route element={<RequirePermission permission={P.UsersView} />}>
              <Route path="/admin/users" element={<AdminUsersPage />} />
              <Route path="/admin/users/:id" element={<AdminUserDetailPage />} />
            </Route>
            <Route element={<RequirePermission permission={P.GroupsView} />}>
              <Route path="/admin/groups" element={<AdminGroupsPage />} />
            </Route>
            <Route element={<RequirePermission permission={P.SupportHandle} />}>
              <Route path="/admin/support" element={<AdminSupportTicketsPage />} />
            </Route>
            <Route element={<RequirePermission permission={P.SubscriptionsView} />}>
              <Route path="/admin/subscriptions" element={<AdminSubscriptionsPage />} />
            </Route>
            <Route element={<RequirePermission permission={P.KycReview} />}>
              <Route path="/admin/kyc" element={<AdminKycPage />} />
            </Route>
            <Route element={<RequirePermission permission={P.FeatureFlagsView} />}>
              <Route path="/admin/feature-flags" element={<AdminFeatureFlagsPage />} />
            </Route>
            <Route element={<RequirePermission permission={P.AnalyticsView} />}>
              <Route path="/admin/analytics" element={<AdminAnalyticsPage />} />
            </Route>
            <Route element={<RequirePermission permission={P.ImportManage} />}>
              <Route path="/admin/import" element={<AdminGroupImportPage />} />
            </Route>
            <Route element={<RequirePermission permission={P.WalletReview} />}>
              <Route path="/admin/wallet-withdrawals" element={<AdminWalletWithdrawalsPage />} />
              <Route path="/admin/wallet-top-ups" element={<AdminInstaPayTopUpsPage />} />
            </Route>
            <Route path="/verify-phone" element={<VerifyPhonePage />} />
            <Route path="/profile" element={<ProfilePage />} />
            <Route path="/settings/security" element={<SecuritySettingsPage />} />
            <Route path="/settings/subscription" element={<SubscriptionPage />} />
          </Route>
        </Route>

        <Route path="/404" element={<NotFoundPage />} />
        <Route path="*" element={<Navigate to="/404" replace />} />
      </Routes>

      {isAuthenticated && requiresTermsAcceptance && <TermsGateModal />}
      <AnalyticsConsentBanner />
    </>
  );
}
