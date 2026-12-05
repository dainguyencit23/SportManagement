import { useCallback, useEffect, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { notificationsApi } from '../../api/endpoints';
import type { NotificationItem } from '../../api/types';
import Icon from '../../components/Icon';
import RequireSignIn from '../../components/RequireSignIn';
import { EmptyState, ErrorState, Skeleton } from '../../components/States';
import { formatRelative } from '../../lib/format';
import { announceNotificationsChanged, notificationTarget, onNotificationsChanged } from '../../lib/notificationEvents';

const PAGE_SIZE = 20;

/** Stitch screen "notifications" (the bell dropdown lives in PlayerLayout). */
export default function NotificationsPage() {
  return (
    <RequireSignIn title="Sign in to see notifications" message="Booking, payment and refund updates appear here once you sign in.">
      <Notifications />
    </RequireSignIn>
  );
}

function Notifications() {
  const navigate = useNavigate();
  const pathname = useLocation().pathname;
  const portal = pathname.startsWith('/owner') ? 'owner' : pathname.startsWith('/admin') ? 'admin' : 'player';
  const [items, setItems] = useState<NotificationItem[] | null>(null);
  const [totalCount, setTotalCount] = useState(0);
  const [unreadCount, setUnreadCount] = useState(0);
  const [page, setPage] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [tab, setTab] = useState<'all' | 'unread'>('all');
  const [error, setError] = useState<string | null>(null);
  const [loadingMore, setLoadingMore] = useState(false);
  const [marking, setMarking] = useState(false);

  const loadFirstPage = useCallback((signal?: AbortSignal) => {
    setError(null);
    notificationsApi
      .list(1, PAGE_SIZE, signal)
      .then((result) => {
        setItems(result.notifications);
        setTotalCount(result.totalCount);
        setUnreadCount(result.unreadCount);
        setPage(1);
        setTotalPages(result.totalPages);
      })
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    loadFirstPage(controller.signal);
    // The bell dropdown can mark items read too; reload so both views agree.
    const stop = onNotificationsChanged('page', () => loadFirstPage());
    return () => {
      controller.abort();
      stop();
    };
  }, [loadFirstPage]);

  async function loadMore() {
    setLoadingMore(true);
    try {
      const result = await notificationsApi.list(page + 1, PAGE_SIZE);
      setItems((current) => {
        const seen = new Set((current ?? []).map((n) => n.id));
        return [...(current ?? []), ...result.notifications.filter((n) => !seen.has(n.id))];
      });
      setPage(result.pageNumber);
      setTotalPages(result.totalPages);
      setUnreadCount(result.unreadCount);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setLoadingMore(false);
    }
  }

  async function markRead(item: NotificationItem) {
    if (item.isRead) return;
    setItems((current) => current?.map((n) => (n.id === item.id ? { ...n, isRead: true } : n)) ?? null);
    setUnreadCount((count) => Math.max(0, count - 1));
    try {
      await notificationsApi.markRead(item.id);
    } catch {
      // Put it back so the list matches the server.
      setItems((current) => current?.map((n) => (n.id === item.id ? { ...n, isRead: false } : n)) ?? null);
      setUnreadCount((count) => count + 1);
      return;
    }
    announceNotificationsChanged('page');
  }

  async function markAll() {
    setMarking(true);
    try {
      await notificationsApi.markAllRead();
      setItems((current) => current?.map((n) => ({ ...n, isRead: true })) ?? null);
      setUnreadCount(0);
      announceNotificationsChanged('page');
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setMarking(false);
    }
  }

  const shown = (items ?? []).filter((n) => tab === 'all' || !n.isRead);

  return (
    <main className="flex-1 px-page-margin pt-gutter-lg pb-24 flex flex-col gap-gutter-lg">
      <div className="flex items-center justify-between gap-gutter-md flex-wrap">
        <h1 className="font-headline text-headline-lg text-light-on-surface">Notifications</h1>
        <button
          type="button"
          onClick={markAll}
          disabled={marking || unreadCount === 0}
          className="inline-flex items-center gap-1.5 px-gutter-md py-2 rounded bg-light-surface-container-lowest border border-light-outline-variant text-light-on-surface font-label text-label-md hover:bg-light-surface-container-low disabled:opacity-60 disabled:cursor-not-allowed"
        >
          <Icon name="done_all" className="text-body-md text-light-primary" />
          Mark all as read
        </button>
      </div>

      <div className="flex items-center gap-gutter-sm border-b border-light-surface-variant pb-2" role="tablist">
        <TabButton active={tab === 'all'} onClick={() => setTab('all')} label={`All (${totalCount})`} />
        <TabButton active={tab === 'unread'} onClick={() => setTab('unread')} label={`Unread (${unreadCount})`} />
      </div>

      {error && <ErrorState message={error} onRetry={() => loadFirstPage()} />}
      {!error && !items && [0, 1, 2].map((i) => <Skeleton key={i} className="h-24" />)}

      {items &&
        shown.length === 0 &&
        (tab === 'unread' ? (
          <EmptyState icon="done_all" title="You're all caught up" message="No unread notifications." />
        ) : (
          <EmptyState icon="notifications" title="No notifications yet" message="Booking, payment and refund updates will appear here." />
        ))}

      {shown.length > 0 && (
        <section className="flex flex-col gap-gutter-sm" role="tabpanel">
          {shown.map((item) => (
            <NotificationCard
              key={item.id}
              item={item}
              onOpen={() => {
                void markRead(item);
                const target = notificationTarget(item, portal);
                if (target) navigate(target);
              }}
            />
          ))}
        </section>
      )}

      {items && page < totalPages && (
        <button
          type="button"
          onClick={loadMore}
          disabled={loadingMore}
          className="self-center inline-flex items-center gap-1.5 px-gutter-lg py-2 rounded border border-light-outline-variant bg-light-surface-container-lowest font-label text-label-md text-light-on-surface hover:bg-light-surface-container-low disabled:opacity-60"
        >
          {loadingMore ? 'Loading…' : 'Load older notifications'}
        </button>
      )}
    </main>
  );
}

function NotificationCard({ item, onOpen }: { item: NotificationItem; onOpen: () => void }) {
  const unread = !item.isRead;
  return (
    // Opening an item marks it as read and goes to its recovery offer or booking, when it has one.
    <button
      type="button"
      onClick={onOpen}
      aria-label={unread ? `${item.title} (unread)` : item.title}
      className={`w-full text-left bg-light-surface-container-lowest rounded-md border shadow-sm p-gutter-lg flex items-start gap-gutter-md hover:bg-light-surface-container-low transition-colors ${
        unread ? 'border-light-primary' : 'border-light-surface-variant'
      }`}
    >
      <span className={`mt-1.5 w-2.5 h-2.5 rounded-full shrink-0 ${unread ? 'bg-light-primary' : 'bg-transparent'}`} />
      <div className="flex-1 min-w-0 flex flex-col gap-1">
        <div className="flex items-start justify-between gap-gutter-sm">
          <span className={`font-title text-title-md ${unread ? 'text-light-on-surface' : 'text-light-on-surface-variant'}`}>{item.title}</span>
          <span className="font-body text-body-sm text-light-on-surface-variant shrink-0">{formatRelative(item.createdAt)}</span>
        </div>
        <p className="font-body text-body-md text-light-on-surface-variant text-pretty">{item.message}</p>
      </div>
    </button>
  );
}

function TabButton({ active, onClick, label }: { active: boolean; onClick: () => void; label: string }) {
  return (
    <button
      type="button"
      role="tab"
      aria-selected={active}
      onClick={onClick}
      className={`px-gutter-md py-1.5 rounded-full font-label text-label-md tabular-nums ${
        active ? 'bg-light-primary text-light-on-primary' : 'bg-light-surface-container-lowest border border-light-outline-variant text-light-on-surface'
      }`}
    >
      {label}
    </button>
  );
}
