import { useEffect, useState } from 'react';
import { Link, NavLink, Outlet, useNavigate } from 'react-router-dom';
import { api } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { initials } from '../lib/format';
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
  const [unread, setUnread] = useState(0);
  const [menuOpen, setMenuOpen] = useState(false);

  useEffect(() => {
    if (!isSignedIn) {
      setUnread(0);
      return;
    }
    const controller = new AbortController();
    api<{ count: number }>('GET', '/api/notifications/unread-count', { signal: controller.signal })
      .then((result) => setUnread(result.count))
      .catch(() => setUnread(0));
    return () => controller.abort();
  }, [isSignedIn]);

  return (
    <header className="sticky top-0 z-30 bg-light-surface-container-lowest border-b border-light-surface-variant px-page-margin py-3 flex items-center justify-between gap-gutter-md">
      <Link to="/" className="flex items-center gap-gutter-sm">
        <span className="inline-flex items-center justify-center w-9 h-9 rounded bg-light-primary text-light-on-primary">
          <Icon name="sports_soccer" className="text-title-lg" />
        </span>
        <span className="font-headline text-title-md text-light-on-surface tracking-tight">SportManagement</span>
      </Link>
      <div className="flex items-center gap-gutter-sm">
        <Link
          to="/?focus=search"
          aria-label="Search centers"
          className="inline-flex items-center justify-center w-10 h-10 rounded-full text-light-on-surface-variant hover:bg-light-surface-container-low transition-colors duration-state-change"
        >
          <Icon name="search" className="text-title-lg" />
        </Link>
        <Link
          to="/notifications"
          aria-label={unread > 0 ? `Notifications, ${unread} unread` : 'Notifications'}
          className="relative inline-flex items-center justify-center w-10 h-10 rounded-full text-light-on-surface-variant hover:bg-light-surface-container-low transition-colors duration-state-change"
        >
          <Icon name="notifications" className="text-title-lg" />
          {unread > 0 && (
            <span className="absolute top-1.5 right-1.5 inline-flex items-center justify-center min-w-4 h-4 px-1 rounded-full bg-light-error text-light-on-error font-label text-label-sm tabular-nums">
              {unread > 99 ? '99+' : unread}
            </span>
          )}
        </Link>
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
