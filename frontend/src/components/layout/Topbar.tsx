import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Bell, ChevronDown, LogOut, Menu, Moon, Sun, User, UserCircle } from 'lucide-react';
import { useAuthStore } from '../../store/authStore';
import { useThemeStore } from '../../store/themeStore';
import { useLogout, useMyProfile } from '../../hooks/useAuth';
import { useNotifications, useMarkAllNotificationsRead, useMarkNotificationRead } from '../../hooks/useNotifications';
import { getAssetUrl } from '../../lib/api';
import { initials, roleLabels, timeAgo, cx } from '../../lib/utils';
import { Badge } from '../ui/Card';

export function Topbar({ onOpenMobile, title }: { onOpenMobile: () => void; title?: string }) {
  const user = useAuthStore((s) => s.user);
  const { theme, toggleTheme } = useThemeStore();
  const logout = useLogout();
  const navigate = useNavigate();
  const [notifOpen, setNotifOpen] = useState(false);
  const [userMenuOpen, setUserMenuOpen] = useState(false);

  // Cheap, cache-shared with ProfilePage (['users', 'me']) - just for the
  // picture, since AuthUser (the login-session object) doesn't carry
  // profilePictureUrl.
  const { data: profile } = useMyProfile();
  const avatarUrl = getAssetUrl(profile?.profilePictureUrl);

  const { data: unread } = useNotifications({ pageNumber: 1, pageSize: 6, isRead: false });
  const markRead = useMarkNotificationRead();
  const markAllRead = useMarkAllNotificationsRead();

  const unreadCount = unread?.totalCount ?? 0;

  // Close either open dropdown with Escape, so keyboard users aren't
  // stuck clicking outside to dismiss them.
  useEffect(() => {
    if (!notifOpen && !userMenuOpen) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        setNotifOpen(false);
        setUserMenuOpen(false);
      }
    };
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [notifOpen, userMenuOpen]);

  return (
    <header className="sticky top-0 z-30 flex items-center justify-between gap-4 border-b border-nile-100 bg-white/85 px-4 py-3 backdrop-blur lg:px-8 dark:border-nile-800 dark:bg-nile-950/85">
      <div className="flex min-w-0 items-center gap-3">
        <button
          onClick={onOpenMobile}
          className="rounded-lg p-2 text-nile-800 hover:bg-sand-100 lg:hidden dark:text-sand-100 dark:hover:bg-nile-800"
          aria-label="فتح القائمة"
        >
          <Menu className="size-5" />
        </button>
        {title && <h1 className="truncate font-display text-lg font-bold text-nile-950 dark:text-sand-50">{title}</h1>}
      </div>

      <div className="flex items-center gap-2">
        <button
          onClick={toggleTheme}
          className="rounded-full p-2.5 text-nile-800 hover:bg-sand-100 dark:text-sand-100 dark:hover:bg-nile-800"
          aria-label={theme === 'dark' ? 'الوضع الفاتح' : 'الوضع الداكن'}
        >
          {theme === 'dark' ? <Sun className="size-5" /> : <Moon className="size-5" />}
        </button>
        <div className="relative">
          <button
            onClick={() => {
              setNotifOpen((v) => !v);
              setUserMenuOpen(false);
            }}
            className="relative rounded-full p-2.5 text-nile-800 hover:bg-sand-100 dark:text-sand-100 dark:hover:bg-nile-800"
            aria-label="الإشعارات"
            aria-haspopup="true"
            aria-expanded={notifOpen}
          >
            <Bell className="size-5" />
            {unreadCount > 0 && (
              <span className="absolute -top-0.5 -left-0.5 flex size-4 items-center justify-center rounded-full bg-gold-600 text-[10px] font-bold text-white">
                {unreadCount > 9 ? '9+' : unreadCount}
              </span>
            )}
          </button>
          {notifOpen && (
            <>
              <div className="fixed inset-0 z-10" onClick={() => setNotifOpen(false)} />
              <div
                role="menu"
                aria-label="الإشعارات"
                className="fixed inset-x-3 top-16 z-20 rounded-2xl border border-nile-100 bg-white shadow-xl shadow-nile-950/10 sm:absolute sm:inset-x-auto sm:top-auto sm:left-0 sm:mt-2 sm:w-80 dark:border-nile-800 dark:bg-nile-900"
              >
                <div className="flex items-center justify-between border-b border-nile-100 px-4 py-3 dark:border-nile-800">
                  <p className="font-display font-bold text-sm text-nile-950 dark:text-sand-50">الإشعارات</p>
                  {unreadCount > 0 && (
                    <button
                      onClick={() => markAllRead.mutate()}
                      className="text-xs font-medium text-nile-600 hover:text-nile-800 dark:text-nile-300 dark:hover:text-sand-50"
                    >
                      تعليم الكل كمقروء
                    </button>
                  )}
                </div>
                <div className="max-h-80 overflow-y-auto">
                  {!unread || unread.items.length === 0 ? (
                    <p className="px-4 py-8 text-center text-sm text-nile-700/50 dark:text-sand-200/50">مفيش إشعارات جديدة</p>
                  ) : (
                    unread.items.map((n) => (
                      <button
                        key={n.id}
                        onClick={() => markRead.mutate(n.id)}
                        className="flex w-full flex-col items-start gap-0.5 border-b border-nile-50 px-4 py-3 text-right last:border-0 hover:bg-sand-50 dark:border-nile-800/60 dark:hover:bg-nile-800/40"
                      >
                        <span className="text-sm font-semibold text-nile-950 dark:text-sand-50">{n.title}</span>
                        <span className="text-xs text-nile-700/70 line-clamp-2 dark:text-sand-200/70">{n.message}</span>
                        <span className="mt-0.5 text-[11px] text-nile-700/40 dark:text-sand-200/40">{timeAgo(n.createdAt)}</span>
                      </button>
                    ))
                  )}
                </div>
                <button
                  onClick={() => {
                    setNotifOpen(false);
                    navigate('/notifications');
                  }}
                  className="block w-full rounded-b-2xl border-t border-nile-100 py-2.5 text-center text-xs font-semibold text-nile-700 hover:bg-sand-50 dark:border-nile-800 dark:text-sand-200 dark:hover:bg-nile-800/40"
                >
                  عرض كل الإشعارات
                </button>
              </div>
            </>
          )}
        </div>

        <div className="relative">
          <button
            onClick={() => {
              setUserMenuOpen((v) => !v);
              setNotifOpen(false);
            }}
            className="flex items-center gap-2 rounded-full py-1 pl-1 pr-2.5 hover:bg-sand-100 dark:hover:bg-nile-800"
            aria-haspopup="true"
            aria-expanded={userMenuOpen}
            aria-label="قائمة المستخدم"
          >
            <span className="hidden text-right sm:block">
              <span className="block text-sm font-semibold text-nile-950 leading-tight dark:text-sand-50">
                {user?.firstName} {user?.lastName}
              </span>
              <span className="block text-[11px] text-nile-700/50 leading-tight dark:text-sand-200/50">
                {user?.roles?.[0] ? roleLabels[user.roles[0]] : ''}
              </span>
            </span>
            <span className="flex size-9 items-center justify-center overflow-hidden rounded-full bg-nile-800 text-xs font-bold text-white">
              {avatarUrl ? (
                <img src={avatarUrl} alt="" className="size-full object-cover" />
              ) : (
                initials(user?.firstName, user?.lastName)
              )}
            </span>
            <ChevronDown className={cx('size-4 text-nile-700/50 transition-transform dark:text-sand-200/50', userMenuOpen && 'rotate-180')} />
          </button>
          {userMenuOpen && (
            <>
              <div className="fixed inset-0 z-10" onClick={() => setUserMenuOpen(false)} />
              <div
                role="menu"
                aria-label="قائمة المستخدم"
                className="fixed inset-x-3 top-16 z-20 rounded-2xl border border-nile-100 bg-white p-1.5 shadow-xl shadow-nile-950/10 sm:absolute sm:inset-x-auto sm:top-auto sm:left-0 sm:mt-2 sm:w-52 dark:border-nile-800 dark:bg-nile-900"
              >
                <div className="flex items-center gap-2 rounded-xl px-3 py-2 text-sm">
                  <User className="size-4 text-nile-700/50 dark:text-sand-200/50" />
                  <span className="truncate text-nile-800 dark:text-sand-100">{user?.email}</span>
                </div>
                {user?.roles?.map((r) => (
                  <div key={r} className="px-3 pb-1.5">
                    <Badge tone="info">{roleLabels[r] ?? r}</Badge>
                  </div>
                ))}
                <button
                  onClick={() => {
                    setUserMenuOpen(false);
                    navigate('/profile');
                  }}
                  className="flex w-full items-center gap-2 rounded-xl px-3 py-2 text-sm font-medium text-nile-800 hover:bg-sand-100 dark:text-sand-100 dark:hover:bg-nile-800"
                >
                  <UserCircle className="size-4 text-nile-700/50 dark:text-sand-200/50" />
                  الملف الشخصي
                </button>
                <button
                  onClick={() => {
                    logout();
                    navigate('/login');
                  }}
                  className="mt-1 flex w-full items-center gap-2 rounded-xl px-3 py-2 text-sm font-medium text-danger-600 hover:bg-danger-100 dark:hover:bg-danger-600/20"
                >
                  <LogOut className="size-4" />
                  تسجيل الخروج
                </button>
              </div>
            </>
          )}
        </div>
      </div>
    </header>
  );
}
