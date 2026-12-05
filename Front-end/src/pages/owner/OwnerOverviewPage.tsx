import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { notificationsApi, ownerBookingsApi, ownerFieldsApi, ownerRefundsApi } from '../../api/endpoints';
import { BookingStatus, type FieldResponse, type NotificationItem, type OwnerBookingRow } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { BookingStatusChip } from '../../components/BookingParts';
import Icon from '../../components/Icon';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { StatCard } from '../../components/OwnerParts';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { bookingReference, formatDate, formatMoney, formatRelative, todayIso } from '../../lib/format';
import { ownerSlotRange, useOwnerCenters } from '../../lib/owner';

/** Stitch screen "owner_overview": counts, today's bookings and the latest notifications. */
export default function OwnerOverviewPage() {
  const { user } = useAuth();
  const { centers, error: centersError, reload } = useOwnerCenters();
  const [fields, setFields] = useState<FieldResponse[] | null>(null);
  const [pendingRefunds, setPendingRefunds] = useState<number | null>(null);
  const [today, setToday] = useState<OwnerBookingRow[] | null>(null);
  const [todayError, setTodayError] = useState<string | null>(null);
  const [notifications, setNotifications] = useState<NotificationItem[] | null>(null);

  // Field counts come from each center's field list (the API has no owner-wide field count).
  useEffect(() => {
    if (!centers) return;
    const controller = new AbortController();
    Promise.all(centers.map((c) => ownerFieldsApi.mine(c.id, controller.signal)))
      .then((lists) => setFields(lists.flat()))
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setFields([]);
      });
    return () => controller.abort();
  }, [centers]);

  useEffect(() => {
    const controller = new AbortController();
    ownerRefundsApi
      .pending(1, 1, controller.signal)
      .then((page) => setPendingRefunds(page.totalCount))
      .catch(() => setPendingRefunds(null));
    ownerBookingsApi
      .list({ date: todayIso(), pageSize: 50 }, controller.signal)
      .then((page) => setToday([...page.items].sort((a, b) => ownerSlotRange(a.bookingSlots).localeCompare(ownerSlotRange(b.bookingSlots)))))
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setTodayError(e.message);
      });
    notificationsApi
      .list(1, 3, controller.signal)
      .then((list) => setNotifications(list.notifications))
      .catch(() => setNotifications([]));
    return () => controller.abort();
  }, []);

  const liveFields = fields?.filter((f) => f.status !== 'Inactive');
  const activeFields = liveFields?.filter((f) => f.status === 'Active').length ?? 0;
  const maintenanceFields = liveFields?.filter((f) => f.status === 'Maintenance').length ?? 0;
  const activeCenters = centers?.filter((c) => c.status === 'Active').length ?? 0;

  return (
    <OwnerMain>
      <OwnerHeader
        title="Today"
        subtitle={<span className="tabular-nums">{formatDate(new Date())} · {user?.name ? `${user.name}'s centers` : 'Your centers'}</span>}
        actions={
          <Link
            to="/owner/check-in"
            className="inline-flex items-center gap-gutter-sm px-gutter-lg py-2.5 rounded bg-accent-lime text-on-accent-lime font-label text-label-lg hover:opacity-95"
          >
            <Icon name="qr_code_scanner" className="text-title-md" />
            Quick check-in
          </Link>
        }
      />

      {centersError && <ErrorState message={centersError} onRetry={reload} />}

      {/* Scoreboard strip: today's numbers in large condensed digits on the dark ink band. */}
      <section
        aria-label="Today's scoreboard"
        className="bg-light-tertiary text-light-on-tertiary rounded-md p-gutter-xl grid grid-cols-1 sm:grid-cols-3 gap-gutter-lg sm:gap-0 sm:divide-x divide-light-on-tertiary/15"
      >
        <StatCard
          label="My sport centers"
          value={centers ? centers.length : '–'}
          footer={
            <span className="font-body text-body-sm text-light-on-tertiary/75">
              {!centers
                ? '…'
                : centers.length === 0
                  ? 'No centers yet'
                  : activeCenters === centers.length
                    ? 'All Active'
                    : `${activeCenters} Active · ${centers.length - activeCenters} other`}
            </span>
          }
        />
        <StatCard
          label="Total fields"
          value={liveFields ? liveFields.length : '–'}
          footer={
            <span className="font-body text-body-sm text-light-on-tertiary/75">
              {liveFields ? `${activeFields} Active · ${maintenanceFields} Maintenance` : '…'}
            </span>
          }
        />
        <StatCard
          label="Pending refunds"
          value={pendingRefunds ?? '–'}
          valueClass={pendingRefunds ? 'text-accent-lime' : 'text-light-on-tertiary'}
          footer={
            <Link to="/owner/refunds" className="font-label text-label-sm text-light-on-tertiary/80 hover:underline self-start">
              Review requests →
            </Link>
          }
        />
      </section>

      <div className="grid grid-cols-1 xl:grid-cols-3 gap-gutter-lg items-start">
        <Card className="xl:col-span-2 flex flex-col gap-gutter-md">
          <div className="flex items-center justify-between">
            <h2 className="font-title text-title-lg uppercase tracking-wider text-light-on-surface">Today&apos;s bookings</h2>
            <Link to={`/owner/bookings?date=${todayIso()}`} className="font-label text-label-md text-light-primary hover:underline">
              View all
            </Link>
          </div>
          {todayError && <ErrorState message={todayError} />}
          {!todayError && !today && [0, 1, 2].map((i) => <Skeleton key={i} className="h-12" />)}
          {today && today.length === 0 && <p className="font-body text-body-md text-light-on-surface-variant py-gutter-md">No bookings today.</p>}
          {today && today.length > 0 && (
            <div className="divide-y divide-light-surface-container-low">
              {today.map((b) => (
                <div key={b.id} className="py-3 flex flex-wrap items-center justify-between gap-gutter-md">
                  <div className="min-w-0">
                    <div className="font-label text-label-lg text-light-on-surface truncate">
                      {b.playerName ?? 'Player'} · {b.fieldName}
                    </div>
                    <div className="font-body text-body-sm text-light-on-surface-variant tabular-nums">
                      {ownerSlotRange(b.bookingSlots)} · {bookingReference(b.id)} · {formatMoney(b.totalPrice)}
                    </div>
                  </div>
                  <div className="flex items-center gap-gutter-sm">
                    <BookingStatusChip status={b.status} />
                    {b.status === BookingStatus.Confirmed && (
                      <Link to="/owner/check-in" className="px-gutter-md py-1.5 rounded bg-light-primary text-light-on-primary font-label text-label-sm">
                        Check in
                      </Link>
                    )}
                    {b.status === BookingStatus.Pending && (
                      <Link
                        to={`/owner/bookings?date=${todayIso()}&booking=${b.id}`}
                        className="px-gutter-md py-1.5 rounded border border-light-outline-variant text-light-on-surface font-label text-label-sm hover:bg-light-surface-container-low"
                      >
                        Review
                      </Link>
                    )}
                  </div>
                </div>
              ))}
            </div>
          )}
        </Card>

        <Card className="flex flex-col gap-gutter-md">
          <div className="flex items-center justify-between">
            <h2 className="font-title text-title-lg uppercase tracking-wider text-light-on-surface">Latest notifications</h2>
            <Link to="/owner/notifications" className="font-label text-label-md text-light-primary hover:underline">
              All
            </Link>
          </div>
          {!notifications && [0, 1, 2].map((i) => <Skeleton key={i} className="h-14" />)}
          {notifications && notifications.length === 0 && <p className="font-body text-body-md text-light-on-surface-variant">No notifications yet.</p>}
          {notifications?.map((n) => {
            const target = ownerTarget(n);
            const body = (
              <>
                <div className="flex items-start justify-between gap-2">
                  <span className="font-label text-label-md text-light-on-surface">{n.title}</span>
                  <span className="font-body text-body-sm text-light-on-surface-variant shrink-0">{formatRelative(n.createdAt)}</span>
                </div>
                <div className="font-body text-body-sm text-light-on-surface-variant">{n.message}</div>
              </>
            );
            return target ? (
              <Link key={n.id} to={target} className="p-gutter-md rounded bg-light-surface-container-low flex flex-col gap-1 hover:bg-light-surface-container">
                {body}
              </Link>
            ) : (
              <div key={n.id} className="p-gutter-md rounded bg-light-surface-container-low flex flex-col gap-1">
                {body}
              </div>
            );
          })}
        </Card>
      </div>
    </OwnerMain>
  );
}

/** Owners open a booking inside the portal rather than the player booking page. */
function ownerTarget(item: NotificationItem) {
  return item.bookingId ? `/owner/bookings?booking=${item.bookingId}` : null;
}
