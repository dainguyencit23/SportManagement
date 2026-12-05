import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { adminBookingsApi, adminCentersApi } from '../../api/endpoints';
import { BookingStatus, type SportCenterResponse } from '../../api/types';
import { FormAlert } from '../../components/Form';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { StatusPill, smallButton, smallDangerButton, smallPrimaryButton } from '../../components/OwnerParts';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { useUserNames } from '../../lib/admin';
import { formatMoney, todayIso } from '../../lib/format';

/** Stitch screen "admin_suspend_center": suspend an Active center (cancel + refund) or reactivate a Suspended one. */
export default function AdminSuspendCenterPage() {
  const { id = '' } = useParams();
  const [center, setCenter] = useState<SportCenterResponse | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [upcoming, setUpcoming] = useState<{ count: number; total: number } | null>(null);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<{ tone: 'success' | 'error'; text: string } | null>(null);
  const owners = useUserNames([center?.ownerId]);

  useEffect(() => {
    const controller = new AbortController();
    adminCentersApi
      .get(id, controller.signal)
      .then(setCenter)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [id, reloadKey]);

  // Upcoming confirmed bookings that a suspension would cancel and refund (first 100 rows of the list).
  useEffect(() => {
    if (center?.status !== 'Active') return;
    const controller = new AbortController();
    const today = todayIso();
    adminBookingsApi
      .list({ sportCenterId: id, status: BookingStatus.Confirmed, pageSize: 100 }, controller.signal)
      .then((page) => {
        const rows = page.items.filter((b) => (b.bookingDate ?? '') >= today);
        setUpcoming({ count: rows.length, total: rows.reduce((sum, b) => sum + b.totalPrice, 0) });
      })
      .catch(() => setUpcoming(null));
    return () => controller.abort();
  }, [center, id]);

  async function suspend() {
    setBusy(true);
    setNotice(null);
    try {
      const result = await adminCentersApi.suspend(id);
      setNotice({
        tone: 'success',
        text: `Center suspended. ${result.cancelledBookings} upcoming booking${result.cancelledBookings === 1 ? ' was' : 's were'} cancelled and refunded; the players were notified.`,
      });
      setReloadKey((k) => k + 1);
    } catch (e) {
      setNotice({ tone: 'error', text: (e as Error).message });
    } finally {
      setBusy(false);
    }
  }

  async function reactivate() {
    setBusy(true);
    setNotice(null);
    try {
      await adminCentersApi.reactivate(id);
      setNotice({ tone: 'success', text: 'Center reactivated. It is listed again and players can book its free slots.' });
      setReloadKey((k) => k + 1);
    } catch (e) {
      setNotice({ tone: 'error', text: (e as Error).message });
    } finally {
      setBusy(false);
    }
  }

  return (
    <OwnerMain narrow>
      <OwnerHeader title="Suspend or reactivate sport center" backTo={`/admin/centers?center=${id}`} />
      {notice && <FormAlert tone={notice.tone}>{notice.text}</FormAlert>}
      {error && <ErrorState message={error} />}
      {!error && !center && <Skeleton className="h-64" />}

      {center && (
        <Card className="flex flex-col gap-gutter-lg">
          <div className="flex items-start justify-between gap-gutter-md">
            <div className="min-w-0">
              <h2 className="font-headline text-headline-md uppercase tracking-wide text-light-on-surface">{center.centerName}</h2>
              <p className="font-body text-body-sm text-light-on-surface-variant">
                Owner: {center.ownerId ? (owners[center.ownerId] ?? '…') : '—'} · {center.fields?.length ?? 0} field
                {center.fields?.length === 1 ? '' : 's'}
              </p>
            </div>
            <StatusPill status={center.status} />
          </div>

          {center.status === 'Active' && (
            <>
              <div className="rounded-md bg-accent-clay text-on-accent-clay p-gutter-md flex flex-col gap-1">
                <span className="font-label text-label-lg">Suspending will cancel and refund every upcoming confirmed booking and notify the players</span>
                <span className="font-body text-body-md tabular-nums">
                  {upcoming === null
                    ? 'Counting upcoming confirmed bookings…'
                    : `${upcoming.count} upcoming confirmed booking${upcoming.count === 1 ? '' : 's'} (total ${formatMoney(upcoming.total)}) will be cancelled and queued for a 100% refund.`}
                </span>
              </div>
              <p className="font-body text-body-sm text-light-on-surface-variant">
                The API records who suspended the center but has no field for a suspension reason.
              </p>
              <div className="flex gap-gutter-sm">
                <Link to={`/admin/centers?center=${id}`} className={`${smallButton} px-gutter-lg py-2`}>
                  Cancel
                </Link>
                <button type="button" disabled={busy} onClick={suspend} className={`${smallDangerButton} px-gutter-lg py-2`}>
                  {busy ? 'Suspending…' : 'Confirm suspension'}
                </button>
              </div>
            </>
          )}

          {center.status === 'Suspended' && (
            <>
              <p className="font-body text-body-md text-light-on-surface">
                Reactivating this sport center restores its public listing and allows players to book available slots again.
              </p>
              <button type="button" disabled={busy} onClick={reactivate} className={`${smallPrimaryButton} self-start px-gutter-lg py-2`}>
                {busy ? 'Reactivating…' : 'Reactivate center'}
              </button>
            </>
          )}

          {center.status !== 'Active' && center.status !== 'Suspended' && (
            <p className="font-body text-body-md text-light-on-surface-variant">
              Only Active centers can be suspended and only Suspended centers can be reactivated.
            </p>
          )}
        </Card>
      )}
    </OwnerMain>
  );
}
