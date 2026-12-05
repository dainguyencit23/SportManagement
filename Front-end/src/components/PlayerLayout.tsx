import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import { notificationsApi } from '../api/endpoints';
import type { NotificationItem } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { initials } from '../lib/format';
import { isAdmin, isOwner } from '../lib/owner';
import { announceNotificationsChanged, notificationTarget, onNotificationsChanged } from '../lib/notificationEvents';
import Icon from './Icon';

const TABS = [
  { to: '/', label: 'Home', icon: 'home', end: true },
  { to: '/bookings', label: 'My Bookings', icon: 'calendar_month' },
  { to: '/favorites', label: 'Favorites', icon: 'favorite' },
  { to: '/notifications', label: 'Notifications', icon: 'notifications' },
  { to: '/account', label: 'Account', icon: 'person' },
];

/** Player shell from the Stitch design: sticky top bar and bottom tab bar. */
export default function PlayerLayout() {
  return (
    <div className="min-h-screen flex flex-col max-w-5xl mx-auto bg-light-surface">
      <TopBar />
      <Outlet />
      <BottomTabBar />
    </div>
  );
}

function TopBar() {
  const { user, isSignedIn, signOut } = useAuth();
  const navigate = useNavigate();
  const [menuOpen, setMenuOpen] = useState(false);
  const location = useLocation();

  useEffect(() => setMenuOpen(false), [location.pathname]);

  return (
    <header className="sticky top-0 z-30 bg-light-surface-container-lowest border-b border-light-surface-variant px-page-margin py-3 flex items-center justify-between gap-gutter-md">
      <Link to="/" className="flex items-center gap-gutter-sm">
        <span className="inline-flex items-center justify-center w-9 h-9 rounded bg-light-primary text-light-on-primary">
          <Icon name="sports_soccer" className="text-title-lg" />
        </span>
        <span className="font-headline text-title-lg uppercase tracking-wider text-light-on-surface">SportManagement</span>
      </Link>
      <div className="flex items-center gap-gutter-sm">
        <Link
          to="/?focus=search"
          aria-label="Search centers"
          className="inline-flex items-center justify-center w-10 h-10 rounded-full text-light-on-surface-variant hover:bg-light-surface-container-low transition-colors duration-state-change"
        >
          <Icon name="search" className="text-title-lg" />
        </Link>
        <NotificationBell />
        {isSignedIn && user ? (
          <div className="relative">
            <button
              type="button"
              aria-label="Account menu"
              aria-expanded={menuOpen}
              onClick={() => setMenuOpen((open) => !open)}
              className="inline-flex items-center justify-center w-9 h-9 rounded-full border border-light-outline-variant bg-light-primary-container text-light-on-primary-container font-label text-label-md"
            >
              {initials(user.name) || <Icon name="person" />}
            </button>
            {menuOpen && (
              <div className="absolute right-0 mt-2 w-48 rounded-md border border-light-surface-variant bg-light-surface-container-lowest shadow-sm py-1 z-40">
                <div className="px-gutter-md py-2 border-b border-light-surface-container-low">
                  <div className="font-label text-label-lg text-light-on-surface truncate">{user.name}</div>
                  <div className="font-body text-body-sm text-light-on-surface-variant">{user.roles.join(', ')}</div>
                </div>
                <Link to="/account" className="block px-gutter-md py-2 font-body text-body-md text-light-on-surface hover:bg-light-surface-container-low">
                  My profile
                </Link>
                {isOwner(user) && (
                  <Link to="/owner" className="block px-gutter-md py-2 font-body text-body-md text-light-on-surface hover:bg-light-surface-container-low">
                    Owner Portal
                  </Link>
                )}
                {isAdmin(user) && (
                  <Link to="/admin" className="block px-gutter-md py-2 font-body text-body-md text-light-on-surface hover:bg-light-surface-container-low">
                    Admin Console
                  </Link>
                )}
                <button
                  type="button"
                  onClick={() => {
                    setMenuOpen(false);
                    signOut();
                    navigate('/');
                  }}
                  className="w-full text-left px-gutter-md py-2 font-body text-body-md text-light-error hover:bg-light-error-container"
                >
                  Sign out
                </button>
              </div>
            )}
          </div>
        ) : (
          <Link
            to="/sign-in"
            className="inline-flex items-center justify-center px-gutter-md py-2 rounded bg-light-primary text-light-on-primary font-label text-label-md hover:opacity-95"
          >
            Sign in
          </Link>
        )}
      </div>
    </header>
  );
}

/** Bell with unread badge; on click shows the latest 5 notifications (Stitch "notifications" dropdown). */
function NotificationBell() {
  const { isSignedIn } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [unread, setUnread] = useState(0);
  const [open, setOpen] = useState(false);
  const [latest, setLatest] = useState<NotificationItem[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const wrapper = useRef<HTMLDivElement>(null);

  const refreshCount = useCallback(() => {
    if (!isSignedIn) {
      setUnread(0);
      return;
    }
    notificationsApi
      .unreadCount()
      .then((result) => setUnread(result.count))
      .catch(() => setUnread(0));
  }, [isSignedIn]);

  // Refresh on sign-in and on every page change, so new notifications show up while browsing.
  useEffect(refreshCount, [refreshCount, location.pathname]);
  useEffect(() => onNotificationsChanged('bell', refreshCount), [refreshCount]);
  useEffect(() => setOpen(false), [location.pathname]);

  useEffect(() => {
    if (!open) return;
    function close(event: MouseEvent) {
      if (wrapper.current && !wrapper.current.contains(event.target as Node)) setOpen(false);
    }
    function escape(event: KeyboardEvent) {
      if (event.key === 'Escape') setOpen(false);
    }
    document.addEventListener('mousedown', close);
    document.addEventListener('keydown', escape);
    return () => {
      document.removeEventListener('mousedown', close);
      document.removeEventListener('keydown', escape);
    };
  }, [open]);

  function toggle() {
    if (!isSignedIn) {
      navigate('/sign-in?redirect=%2Fnotifications');
      return;
    }
    if (open) {
      setOpen(false);
      return;
    }
    setOpen(true);
    setLatest(null);
    setError(null);
    notificationsApi
      .list(1, 5)
      .then((result) => {
        setLatest(result.notifications);
        setUnread(result.unreadCount);
      })
      .catch((e: Error) => setError(e.message));
  }

  async function openItem(item: NotificationItem) {
    const target = notificationTarget(item);
    if (target) {
      setOpen(false);
      navigate(target);
    }
    if (item.isRead) return;
    setLatest((current) => current?.map((n) => (n.id === item.id ? { ...n, isRead: true } : n)) ?? null);
    setUnread((count) => Math.max(0, count - 1));
    try {
      await notificationsApi.markRead(item.id);
      announceNotificationsChanged('bell');
    } catch {
      refreshCount();
    }
  }

  return (
    <div ref={wrapper} className="relative">
      <button
        type="button"
        onClick={toggle}
        aria-haspopup="true"
        aria-expanded={open}
        aria-label={unread > 0 ? `Notifications, ${unread} unread` : 'Notifications'}
        className="relative inline-flex items-center justify-center w-10 h-10 rounded-full text-light-on-surface-variant hover:bg-light-surface-container-low transition-colors duration-state-change"
      >
        <Icon name="notifications" filled={open} className="text-title-lg" />
        {unread > 0 && (
          <span className="absolute top-1.5 right-1.5 inline-flex items-center justify-center min-w-4 h-4 px-1 rounded-full bg-light-error text-light-on-error font-label text-label-sm tabular-nums">
            {unread > 99 ? '99+' : unread}
          </span>
        )}
      </button>
      {open && (
        <section
          aria-label="Latest notifications"
          className="absolute right-0 mt-2 w-80 max-w-[calc(100vw-2rem)] bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-md overflow-hidden z-40"
        >
          <div className="px-gutter-lg py-2.5 border-b border-light-surface-variant flex items-center justify-between">
            <span className="font-label text-label-lg text-light-on-surface">Notifications</span>
            <span className="font-label text-label-sm text-light-primary tabular-nums">{unread} unread</span>
          </div>
          {error && <p className="px-gutter-lg py-3 font-body text-body-sm text-light-error">{error}</p>}
          {!error && !latest && <p className="px-gutter-lg py-3 font-body text-body-sm text-light-on-surface-variant">Loading…</p>}
          {latest && latest.length === 0 && (
            <p className="px-gutter-lg py-3 font-body text-body-sm text-light-on-surface-variant">No notifications yet.</p>
          )}
          {latest && latest.length > 0 && (
            <div className="divide-y divide-light-surface-container-low">
              {latest.map((item) => (
                <button
                  key={item.id}
                  type="button"
                  onClick={() => openItem(item)}
                  className="block w-full text-left px-gutter-lg py-2.5 hover:bg-light-surface-container-low"
                >
                  <div className="flex items-center justify-between gap-2">
                    <span className={`font-label text-label-md truncate ${item.isRead ? 'text-light-on-surface-variant' : 'text-light-on-surface'}`}>
                      {item.title}
                    </span>
                    {!item.isRead && <span className="w-2 h-2 rounded-full bg-light-primary shrink-0" aria-label="Unread" />}
                  </div>
                  <p className="font-body text-body-sm text-light-on-surface-variant truncate">{item.message}</p>
                </button>
              ))}
            </div>
          )}
          <Link
            to="/notifications"
            className="block px-gutter-lg py-2.5 text-center border-t border-light-surface-variant bg-light-surface-container-low font-label text-label-md text-light-primary hover:underline"
          >
            View all
          </Link>
        </section>
      )}
    </div>
  );
}

function BottomTabBar() {
  return (
    <nav aria-label="Player navigation" className="fixed bottom-0 inset-x-0 z-30 bg-light-surface-container-lowest border-t border-light-surface-variant">
      <div className="max-w-5xl mx-auto grid grid-cols-5">
        {TABS.map((tab) => (
          <NavLink
            key={tab.to}
            to={tab.to}
            end={tab.end}
            className={({ isActive }) =>
              `flex flex-col items-center justify-center py-2 gap-0.5 ${
                isActive ? 'text-light-primary' : 'text-light-on-surface-variant hover:text-light-on-surface'
              }`
            }
          >
            {({ isActive }) => (
              <>
                <Icon name={tab.icon === 'favorite' && !isActive ? 'favorite_border' : tab.icon} filled={isActive} className="text-title-lg" />
                <span className="font-label text-label-sm">{tab.label}</span>
              </>
            )}
          </NavLink>
        ))}
      </div>
    </nav>
  );
}
