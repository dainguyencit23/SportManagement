import { useCallback, useEffect, useState, type ReactNode } from 'react';
import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import { adminUsersApi, ownerRefundsApi } from '../api/endpoints';
import { useAuth } from '../auth/AuthContext';
import { isAdmin, isOwner, onOwnerDataChanged } from '../lib/owner';
import Avatar from './Avatar';
import Icon from './Icon';
import { EmptyState } from './States';

type Portal = 'owner' | 'admin';

const OWNER_NAV = [
  { to: '/owner', label: 'Overview', icon: 'dashboard', end: true },
  { to: '/owner/centers', label: 'My Centers', icon: 'stadium' },
  { to: '/owner/fields', label: 'Fields', icon: 'grid_view' },
  { to: '/owner/bookings', label: 'Bookings', icon: 'calendar_month' },
  {
    to: '/owner/refunds',
    label: 'Pending Refunds',
    icon: 'currency_exchange',
    badge: true,
  },
  { to: '/owner/reviews', label: 'Reviews', icon: 'reviews' },
  { to: '/owner/notifications', label: 'Notifications', icon: 'notifications' },
  { to: '/owner/account', label: 'Account', icon: 'person' },
];

const ADMIN_NAV = [
  { to: '/admin', label: 'Users', icon: 'group', end: true, badge: true },
  { to: '/admin/centers', label: 'Sport Centers', icon: 'stadium' },
  { to: '/admin/services', label: 'Services', icon: 'inventory_2' },
  { to: '/admin/bookings', label: 'Bookings', icon: 'calendar_month' },
  { to: '/admin/reviews', label: 'Review Moderation', icon: 'rate_review' },
  { to: '/admin/notifications', label: 'Notifications', icon: 'notifications' },
  { to: '/admin/account', label: 'Account', icon: 'person' },
];

const PORTALS = {
  owner: {
    nav: OWNER_NAV,
    home: '/owner',
    title: 'Owner Portal',
    allowed: isOwner,
    signInMessage: 'Sign in with an owner account to manage your centers.',
    deniedTitle: 'Owners only',
    deniedMessage: 'This area is for sport center owners. Your account does not have the Owner role.',
    roleLabel: 'Owner',
    // Badge: refund requests waiting for the owner.
    badgeCount: () => ownerRefundsApi.pending(1, 1).then((page) => page.totalCount),
  },
  admin: {
    nav: ADMIN_NAV,
    home: '/admin',
    title: 'Admin Console',
    allowed: isAdmin,
    signInMessage: 'Sign in with an admin account to manage the platform.',
    deniedTitle: 'Admins only',
    deniedMessage: 'This area is for platform administrators. Your account does not have the Admin role.',
    roleLabel: 'Admin',
    // Badge: owner accounts waiting for approval.
    badgeCount: () => adminUsersApi.search({ status: 'Pending', role: 'Owner', pageSize: 1 }).then((page) => page.totalCount),
  },
} as const;

/** Owner Portal shell from the Stitch design: dark left sidebar on desktop, drawer on small screens. */
export default function OwnerLayout() {
  return <PortalLayout portal="owner" />;
}

/** Admin Console shell: same dark sidebar as the Owner Portal with the admin menu. */
export function AdminLayout() {
  return <PortalLayout portal="admin" />;
}

function PortalLayout({ portal }: { portal: Portal }) {
  const config = PORTALS[portal];
  const { user, isSignedIn } = useAuth();
  const location = useLocation();
  const [drawerOpen, setDrawerOpen] = useState(false);

  useEffect(() => setDrawerOpen(false), [location.pathname]);

  if (!isSignedIn) {
    const redirect = encodeURIComponent(location.pathname + location.search);
    return (
      <Centered>
        <EmptyState
          icon="lock"
          title={config.title}
          message={config.signInMessage}
          action={{ label: 'Sign in', to: `/sign-in?redirect=${redirect}` }}
        />
      </Centered>
    );
  }
  if (!config.allowed(user)) {
    return (
      <Centered>
        <EmptyState
          icon="block"
          title={config.deniedTitle}
          message={config.deniedMessage}
          action={{ label: 'Back to home', to: '/' }}
        />
      </Centered>
    );
  }

  return (
    <div className="min-h-screen flex bg-light-surface">
      <aside className="hidden lg:flex w-60 shrink-0 sticky top-0 h-screen">
        <Sidebar portal={portal} />
      </aside>

      {drawerOpen && (
        <div className="lg:hidden fixed inset-0 z-40 flex">
          <button type="button" aria-label="Close menu" className="absolute inset-0 bg-black/30" onClick={() => setDrawerOpen(false)} />
          <div className="relative w-64 h-full shadow-sm">
            <Sidebar portal={portal} />
          </div>
        </div>
      )}

      <div className="flex-1 min-w-0 flex flex-col">
        <header className="lg:hidden sticky top-0 z-30 bg-light-surface-container-lowest border-b border-light-surface-variant px-page-margin py-3 flex items-center gap-gutter-sm">
          <button
            type="button"
            aria-label="Open menu"
            onClick={() => setDrawerOpen(true)}
            className="inline-flex items-center justify-center w-10 h-10 rounded-full text-light-on-surface hover:bg-light-surface-container-low"
          >
            <Icon name="menu" className="text-title-lg" />
          </button>
          <Brand portal={portal} />
        </header>
        <Outlet />
      </div>
    </div>
  );
}

function Centered({ children }: { children: ReactNode }) {
  return (
    <div className="min-h-screen flex items-center justify-center p-page-margin bg-light-surface">
      <div className="w-full max-w-md">{children}</div>
    </div>
  );
}

function Brand({ portal, dark = false }: { portal: Portal; dark?: boolean }) {
  return (
    <Link to={PORTALS[portal].home} className="flex items-center gap-gutter-sm px-gutter-lg">
      <span className="inline-flex items-center justify-center w-9 h-9 rounded bg-light-primary text-light-on-primary">
        <Icon name="sports_soccer" className="text-title-lg" />
      </span>
      <div>
        <div className={`font-headline text-title-md uppercase tracking-wider leading-tight ${dark ? 'text-light-on-tertiary' : 'text-light-on-surface'}`}>SportManagement</div>
        <div className={`font-label text-label-sm ${dark ? 'text-light-on-tertiary/60' : 'text-light-primary'}`}>{PORTALS[portal].title}</div>
      </div>
    </Link>
  );
}

function Sidebar({ portal }: { portal: Portal }) {
  const config = PORTALS[portal];
  const { user, signOut } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [pending, setPending] = useState(0);

  const refresh = useCallback(() => {
    config
      .badgeCount()
      .then(setPending)
      .catch(() => setPending(0));
  }, [config]);
  useEffect(refresh, [refresh, location.pathname]);
  useEffect(() => onOwnerDataChanged(refresh), [refresh]);

  return (
    <div className="w-full h-full overflow-y-auto bg-light-tertiary text-light-on-tertiary flex flex-col justify-between py-gutter-lg gap-gutter-lg">
      <div className="flex flex-col gap-gutter-xl">
        <Brand portal={portal} dark />
        <nav aria-label="Owner navigation" className="flex flex-col gap-1">
          {config.nav.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              end={'end' in item ? item.end : undefined}
              className={({ isActive }) =>
                `flex items-center justify-between gap-gutter-md px-gutter-lg py-2.5 font-label text-label-lg transition-colors duration-state-change ${
                  isActive ? 'bg-white/[0.06] text-light-on-tertiary shadow-[inset_3px_0_0_#D6FF3D]' : 'text-light-on-tertiary/75 hover:text-light-on-tertiary hover:bg-white/[0.03]'
                }`
              }
            >
              <span className="flex items-center gap-gutter-md">
                <Icon name={item.icon} className="text-title-md" />
                <span>{item.label}</span>
              </span>
              {'badge' in item && item.badge && pending > 0 && (
                <span className="px-2 py-0.5 rounded-full bg-accent-lime text-on-accent-lime font-label text-label-sm tabular-nums">{pending}</span>
              )}
            </NavLink>
          ))}
        </nav>
      </div>
      <div className="pt-gutter-md mx-gutter-lg border-t border-light-on-tertiary/15 flex items-center gap-gutter-sm">
        <Avatar name={user?.name ?? ''} className="w-9 h-9 text-label-md" />
        <div className="min-w-0 flex-1">
          <div className="font-label text-label-md text-light-on-tertiary truncate">{user?.name}</div>
          <div className="font-body text-body-sm text-light-on-tertiary/70 truncate">{config.roleLabel}</div>
        </div>
        <button
          type="button"
          aria-label="Sign out"
          title="Sign out"
          onClick={() => {
            signOut();
            navigate('/');
          }}
          className="inline-flex items-center justify-center w-9 h-9 rounded-full text-light-on-tertiary/70 hover:bg-white/10 hover:text-light-on-tertiary"
        >
          <Icon name="logout" className="text-title-md" />
        </button>
      </div>
    </div>
  );
}

/** Page title row used by every owner screen. */
export function OwnerHeader({ title, subtitle, backTo, actions }: { title: string; subtitle?: ReactNode; backTo?: string; actions?: ReactNode }) {
  return (
    <header className="flex flex-wrap items-center justify-between gap-gutter-md">
      <div className="flex items-center gap-gutter-sm min-w-0">
        {backTo && (
          <Link
            to={backTo}
            aria-label="Back"
            className="inline-flex items-center justify-center w-9 h-9 rounded-full hover:bg-light-surface-container-low text-light-on-surface shrink-0"
          >
            <Icon name="arrow_back" className="text-title-lg" />
          </Link>
        )}
        <div className="min-w-0">
          <h1 className="font-headline text-headline-lg uppercase tracking-wide text-light-on-surface">{title}</h1>
          {subtitle && <div className="font-body text-body-md text-light-on-surface-variant">{subtitle}</div>}
        </div>
      </div>
      {actions && <div className="flex flex-wrap items-center gap-gutter-sm">{actions}</div>}
    </header>
  );
}

/** Main column of an owner screen. */
export function OwnerMain({ children, narrow = false }: { children: ReactNode; narrow?: boolean }) {
  return <main className={`flex-1 p-page-margin lg:p-gutter-xl flex flex-col gap-gutter-xl w-full ${narrow ? 'max-w-4xl' : ''}`}>{children}</main>;
}
