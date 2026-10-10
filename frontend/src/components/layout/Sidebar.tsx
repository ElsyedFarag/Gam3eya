import { useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { NavLink } from 'react-router-dom';
import {
  LayoutGrid,
  Users2,
  Mail,
  Bell,
  AlertCircle,
  CalendarClock,
  BarChart3,
  FileSpreadsheet,
  ShieldCheck,
  ToggleRight,
  Shield,
  Coins,
  Banknote,
  UserCircle,
  LayoutDashboard,
  UserCog,
  Building2,
  CreditCard,
  IdCard,
  WalletCards,
  ChevronLeft,
  ChevronRight,
  LifeBuoy,
} from 'lucide-react';
import { useStaffAccess } from '../../hooks/useStaffAccess';
import { P, type Permission } from '../../lib/permissions';
import { useSidebarStore } from '../../store/sidebarStore';
import { cx } from '../../lib/utils';

const navItems = [
  { to: '/dashboard', label: 'الرئيسية', icon: LayoutGrid, end: true },
  { to: '/groups', label: 'الجمعيات', icon: Users2 },
  { to: '/installments/overdue', label: 'الأقساط المتأخرة', icon: AlertCircle },
  { to: '/installments/upcoming', label: 'الأقساط القادمة', icon: CalendarClock },
  { to: '/invitations', label: 'دعواتي', icon: Mail },
  { to: '/guarantees', label: 'الضمانات', icon: Shield },
  { to: '/cash-payment-requests', label: 'طلبات الدفع الكاش', icon: Banknote },
  { to: '/wallet', label: 'المحفظة', icon: WalletCards },
  { to: '/notifications', label: 'الإشعارات', icon: Bell },
  { to: '/support', label: 'الدعم الفني', icon: LifeBuoy },
  { to: '/profile', label: 'الملف الشخصي', icon: UserCircle },
  { to: '/settings/subscription', label: 'الاشتراك', icon: CreditCard },
  { to: '/settings/security', label: 'الأمان', icon: ShieldCheck },
];

// Each entry is shown only to staff whose role carries `permission` (the same permission the
// API checks - see lib/permissions.ts). Hiding is a courtesy; the server enforces it.
const adminNavItems: { to: string; label: string; icon: typeof Shield; permission: Permission; end?: boolean }[] = [
  { to: '/admin', label: 'لوحة تحكم الإدارة', icon: LayoutDashboard, end: true, permission: P.DashboardView },
  { to: '/admin/staff', label: 'فريق الإدارة', icon: Shield, permission: P.StaffManage },
  { to: '/admin/users', label: 'المستخدمون', icon: UserCog, permission: P.UsersView },
  { to: '/admin/groups', label: 'كل الجمعيات', icon: Building2, permission: P.GroupsView },
  { to: '/admin/support', label: 'تذاكر الدعم', icon: LifeBuoy, permission: P.SupportHandle },
  { to: '/admin/subscriptions', label: 'إدارة الاشتراكات', icon: CreditCard, permission: P.SubscriptionsView },
  { to: '/admin/kyc', label: 'توثيق الهوية (KYC)', icon: IdCard, permission: P.KycReview },
  { to: '/admin/wallet-withdrawals', label: 'طلبات سحب المحفظة', icon: WalletCards, permission: P.WalletReview },
  { to: '/admin/wallet-top-ups', label: 'شحن المحفظة (إنستاباي)', icon: WalletCards, permission: P.WalletReview },
  { to: '/admin/import', label: 'استيراد جمعية من Excel', icon: FileSpreadsheet, permission: P.ImportManage },
  { to: '/admin/analytics', label: 'التقارير والتحليلات', icon: BarChart3, permission: P.AnalyticsView },
  { to: '/admin/feature-flags', label: 'الميزات (Feature Flags)', icon: ToggleRight, permission: P.FeatureFlagsView },
  { to: '/audit-logs', label: 'سجلات التدقيق', icon: ShieldCheck, permission: P.AuditView },
];

/** Width of the collapsed ("mini rail") sidebar - keep in sync with the
 * `lg:w-20` class on <aside> below. Used to place the portaled tooltip
 * just outside the rail without needing to measure the rail itself. */
const COLLAPSED_RAIL_PX = 80;

/**
 * Renders one nav link. When `collapsed` (desktop-only "mini rail" mode -
 * see useSidebarStore), the label collapses to a hover tooltip instead of
 * disappearing entirely, so the rail stays usable without a second click.
 * `collapsed` never affects the mobile drawer (all `lg:` classes below),
 * which always renders full-width regardless of the desktop preference.
 *
 * The tooltip is rendered through a portal into document.body rather
 * than inline, and positioned from the hovered link's own
 * getBoundingClientRect() - `nav`'s vertical scrollbar means it has to
 * clip horizontal overflow too (see the overflow-x-hidden below), and an
 * inline tooltip would get clipped by that same boundary since it lives
 * far outside the narrow collapsed rail. Portaling it out to <body>
 * keeps it fully visible regardless of nav's own overflow handling.
 */
function SidebarLink({
  to,
  label,
  icon: Icon,
  end,
  collapsed,
  onClick,
}: {
  to: string;
  label: string;
  icon: React.ElementType;
  end?: boolean;
  collapsed: boolean;
  onClick: () => void;
}) {
  const linkRef = useRef<HTMLAnchorElement>(null);
  const [tooltipTop, setTooltipTop] = useState<number | null>(null);

  function showTooltip() {
    if (!collapsed || !linkRef.current || window.innerWidth < 1024) return;
    const rect = linkRef.current.getBoundingClientRect();
    setTooltipTop(rect.top + rect.height / 2);
  }

  return (
    <>
      <NavLink
        ref={linkRef}
        to={to}
        end={end}
        onClick={onClick}
        onMouseEnter={showTooltip}
        onMouseLeave={() => setTooltipTop(null)}
        className={({ isActive }) =>
          cx(
            'flex items-center gap-3 rounded-xl px-3.5 py-2.5 text-sm font-medium transition-colors',
            collapsed && 'lg:justify-center lg:px-0',
            isActive ? 'bg-white/10 text-white' : 'text-nile-100/70 hover:bg-white/5 hover:text-white',
          )
        }
      >
        <Icon className="size-[18px] shrink-0" />
        <span className={cx(collapsed && 'lg:hidden')}>{label}</span>
      </NavLink>
      {collapsed &&
        tooltipTop !== null &&
        createPortal(
          <span
            className="pointer-events-none fixed z-[60] -translate-y-1/2 whitespace-nowrap rounded-lg bg-nile-900 px-2.5 py-1.5 text-xs font-medium text-sand-50 shadow-lg shadow-nile-950/20 dark:border dark:border-nile-700 dark:bg-nile-800"
            style={{ top: tooltipTop, right: COLLAPSED_RAIL_PX + 12 }}
            role="tooltip"
          >
            {label}
          </span>,
          document.body,
        )}
    </>
  );
}

export function Sidebar({ mobileOpen, onCloseMobile }: { mobileOpen: boolean; onCloseMobile: () => void }) {
  const { can } = useStaffAccess();
  const visibleAdminItems = adminNavItems.filter((item) => can(item.permission));
  const { collapsed, toggleCollapsed } = useSidebarStore();

  return (
    <>
      {mobileOpen && (
        <div className="fixed inset-0 z-40 bg-nile-950/40 lg:hidden" onClick={onCloseMobile} aria-hidden />
      )}
      <aside
        className={cx(
          'fixed inset-y-0 right-0 z-50 flex w-64 flex-col bg-nile-950 text-nile-50 transition-transform duration-200 lg:sticky lg:top-0 lg:h-screen lg:translate-x-0 lg:transition-[width] lg:duration-200 lg:ease-in-out',
          mobileOpen ? 'translate-x-0' : 'translate-x-full lg:translate-x-0',
          collapsed ? 'lg:w-20' : 'lg:w-64',
        )}
      >
        {/* Collapse/expand toggle - desktop-only "mini rail" affordance,
            sitting on the sidebar's inner edge (the boundary with the
            main content, since the aside itself is docked to the
            screen's right edge in this RTL layout). Hidden on the mobile
            drawer, which has its own overlay-tap-to-close behavior. */}
        <button
          type="button"
          onClick={toggleCollapsed}
          aria-label={collapsed ? 'توسيع القائمة الجانبية' : 'طي القائمة الجانبية'}
          title={collapsed ? 'توسيع القائمة' : 'طي القائمة'}
          className="absolute -left-3.5 top-7 z-10 hidden size-7 items-center justify-center rounded-full border border-nile-200 bg-white text-nile-700 shadow-md transition-colors hover:bg-nile-50 hover:text-nile-950 lg:flex dark:border-nile-700 dark:bg-nile-900 dark:text-sand-200 dark:hover:bg-nile-800 dark:hover:text-sand-50"
        >
          {collapsed ? <ChevronLeft className="size-4" /> : <ChevronRight className="size-4" />}
        </button>

        <div
          className={cx(
            'pattern-weave flex items-center gap-2.5 border-b border-white/10 px-5 py-5',
            collapsed && 'lg:justify-center lg:px-3',
          )}
        >
          <div className="flex size-10 shrink-0 items-center justify-center rounded-xl bg-gold-600 text-nile-950 shadow-inner">
            <Coins className="size-5" />
          </div>
          <div className={cx(collapsed && 'lg:hidden')}>
            <p className="font-display text-lg font-extrabold leading-none">جمعية</p>
            <p className="mt-1 text-[11px] text-nile-200/70">إدارة الجمعيات المالية</p>
          </div>
        </div>

        {/* overflow-x-hidden alongside overflow-y-auto is deliberate,
            not just a style nicety: the two need to be set together, or
            the CSS overflow spec forces the unset axis to compute to
            `auto` too - which is exactly what made the rail show a
            horizontal scrollbar before this was added (nothing here
            needs to scroll sideways, and the collapsed-state tooltips
            portal out to <body> instead of relying on overflow here -
            see SidebarLink above). */}
        <nav className="flex-1 space-y-1 overflow-y-auto overflow-x-hidden px-3 py-4">
          {navItems.map((item) => (
            <SidebarLink key={item.to} {...item} collapsed={collapsed} onClick={onCloseMobile} />
          ))}

          {visibleAdminItems.length > 0 && (
            <>
              <p
                className={cx(
                  'px-3.5 pb-1.5 pt-4 text-[11px] font-semibold uppercase tracking-wide text-nile-200/40',
                  collapsed && 'lg:hidden',
                )}
              >
                الإدارة
              </p>
              {collapsed && <div className="mx-3 my-2 hidden border-t border-white/10 lg:block" aria-hidden />}
              {visibleAdminItems.map((item) => (
                <SidebarLink
                  key={item.to}
                  to={item.to}
                  label={item.label}
                  icon={item.icon}
                  end={item.end}
                  collapsed={collapsed}
                  onClick={onCloseMobile}
                />
              ))}
            </>
          )}
        </nav>

        <div
          className={cx(
            'border-t border-white/10 px-5 py-4 text-[11px] text-nile-200/50',
            collapsed && 'lg:hidden',
          )}
        >
          نسخة تجريبية · جمعية 2026
        </div>
      </aside>
    </>
  );
}
