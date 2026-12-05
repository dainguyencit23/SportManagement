import { useCallback, useEffect, useState } from 'react';
import { Link, Navigate } from 'react-router-dom';
import { holdSlotsApi } from '../../api/endpoints';
import type { AvailableSlot, HoldSlotResponse } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import ContextHeader from '../../components/ContextHeader';
import Icon from '../../components/Icon';
import { ErrorState, Skeleton } from '../../components/States';
import { fieldLabel, loadFieldContext, loadSlotMap, slotTimes, type FieldContext } from '../../lib/bookingContext';
import { formatClock, formatDate, formatTimeRange, parseUtc } from '../../lib/format';

interface HoldView {
  hold: HoldSlotResponse;
  context: FieldContext;
  slots: AvailableSlot[];
}

/** Stitch screen "my_holds": the player's active slot holds. */
export default function MyHoldsPage() {
  const { isSignedIn } = useAuth();
  const [holds, setHolds] = useState<HoldView[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [releasing, setReleasing] = useState<string | null>(null);

  const load = useCallback(async (signal?: AbortSignal) => {
    setError(null);
    try {
      const [mine, slotMap] = await Promise.all([holdSlotsApi.mine(signal), loadSlotMap()]);
      const views = await Promise.all(
        mine.map(async (hold) => ({ hold, context: await loadFieldContext(hold.fieldId), slots: slotTimes(hold.timeSlotIds, slotMap) })),
      );
      setHolds(views);
    } catch (e) {
      if ((e as Error).name !== 'AbortError') setError((e as Error).message);
    }
  }, []);

  useEffect(() => {
    if (!isSignedIn) return;
    const controller = new AbortController();
    load(controller.signal);
    return () => controller.abort();
  }, [isSignedIn, load]);

  // Drop holds from the list once they pass their expiry time.
  useEffect(() => {
    if (!holds || holds.length === 0) return;
    const timer = setInterval(() => {
      const now = Date.now();
      setHolds((current) => current?.filter((v) => (parseUtc(v.hold.expiresAt)?.getTime() ?? 0) > now) ?? null);
    }, 15000);
    return () => clearInterval(timer);
  }, [holds]);

  if (!isSignedIn) return <Navigate to="/sign-in?redirect=%2Fholds" replace />;

  async function release(id: string) {
    setReleasing(id);
    try {
      await holdSlotsApi.release(id);
      setHolds((current) => current?.filter((v) => v.hold.holdSlotId !== id) ?? null);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setReleasing(null);
    }
  }

  return (
    <div className="min-h-screen flex flex-col max-w-3xl mx-auto bg-light-surface">
      <ContextHeader title="My active holds" backTo="/" backLabel="Back to home" />
      <main className="flex-1 px-page-margin pt-gutter-lg pb-12 flex flex-col gap-gutter-lg">
        {error && <ErrorState message={error} onRetry={() => load()} />}
        {!error && !holds && [0, 1].map((i) => <Skeleton key={i} className="h-40" />)}

        {holds && holds.length > 0 && (
          <>
            <p className="font-body text-body-md text-light-on-surface-variant tabular-nums">
              {holds.length === 1 ? '1 active slot hold' : `${holds.length} active slot holds`}
            </p>
            <section className="flex flex-col gap-gutter-md">
              {holds.map(({ hold, context, slots }) => {
                const expiresAt = parseUtc(hold.expiresAt);
                return (
                  <article
                    key={hold.holdSlotId}
                    className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col gap-gutter-md"
                  >
                    <div className="flex items-start justify-between gap-gutter-md">
                      <div className="min-w-0">
                        <h2 className="font-title text-title-md text-light-on-surface">{fieldLabel(context.field)}</h2>
                        <p className="font-body text-body-sm text-light-on-surface-variant truncate">{context.centerName}</p>
                      </div>
                      {expiresAt && (
                        <span className="shrink-0 inline-flex items-center gap-1 px-2.5 py-1 rounded-full bg-status-amber-bg text-status-amber-text font-label text-label-sm tabular-nums">
                          <Icon name="timer" className="text-body-md" />
                          Expires at {formatClock(expiresAt)}
                        </span>
                      )}
                    </div>
                    <div className="flex flex-wrap gap-gutter-sm">
                      <span className="px-2.5 py-1 rounded-full bg-light-surface-container-low text-light-on-surface font-label text-label-md tabular-nums">
                        {formatDate(hold.bookingDate)}
                      </span>
                      {slots.map((slot) => (
                        <span
                          key={slot.slotId}
                          className="px-2.5 py-1 rounded-full bg-light-primary-container text-light-on-primary-container font-label text-label-md tabular-nums"
                        >
                          {formatTimeRange(slot.startTime, slot.endTime)}
                        </span>
                      ))}
                    </div>
                    <div className="grid grid-cols-2 gap-gutter-sm">
                      <button
                        type="button"
                        onClick={() => release(hold.holdSlotId)}
                        disabled={releasing !== null}
                        className="inline-flex items-center justify-center px-gutter-md py-2.5 rounded border border-light-outline-variant bg-light-surface-container-lowest text-light-on-surface font-label text-label-lg hover:bg-light-surface-container-low disabled:opacity-60"
                      >
                        {releasing === hold.holdSlotId ? 'Releasing…' : 'Release'}
                      </button>
                      <Link
                        to={`/booking/hold/${hold.holdSlotId}`}
                        className="inline-flex items-center justify-center px-gutter-md py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:opacity-95"
                      >
                        Continue booking
                      </Link>
                    </div>
                  </article>
                );
              })}
            </section>
          </>
        )}

        {holds && holds.length === 0 && (
          <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-xl flex flex-col items-center text-center gap-gutter-md">
            <span className="inline-flex items-center justify-center w-14 h-14 rounded-full bg-light-primary-container text-light-primary">
              <Icon name="event_available" className="text-headline-lg" />
            </span>
            <h2 className="font-title text-title-lg text-light-on-surface">No active holds</h2>
            <p className="font-body text-body-md text-light-on-surface-variant max-w-sm">
              When you select time slots on a field, they are held for 15 minutes while you finish booking.
            </p>
            <Link to="/" className="inline-flex items-center justify-center px-gutter-lg py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg">
              Find a center
            </Link>
          </section>
        )}
      </main>
    </div>
  );
}
