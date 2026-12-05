import { useEffect, useState } from 'react';
import { Link, Navigate, useParams } from 'react-router-dom';
import { ApiError } from '../../api/client';
import { recoveriesApi } from '../../api/endpoints';
import type { AvailableSlot, RecoveryOptions } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import ContextHeader from '../../components/ContextHeader';
import { primaryButton } from '../../components/Form';
import Icon from '../../components/Icon';
import RecoveryClosed from '../../components/RecoveryClosed';
import { EmptyState, ErrorState, Skeleton } from '../../components/States';
import { fieldLabel, loadSlotMap } from '../../lib/bookingContext';
import { bookingReference, formatClock, formatDate, formatMoney, formatTimeRange } from '../../lib/format';
import { isOfferClosedError, parseLocal } from '../../lib/recovery';
import { slotRangeText } from '../../lib/useBookingView';
import { useRecoveryContext } from '../../lib/useRecoveryContext';

/** Stitch screen "replacement_options_recovery". */
export default function ReplacementOptionsPage() {
  const { id = '' } = useParams();
  const { isSignedIn } = useAuth();
  const { notification, booking, context } = useRecoveryContext(id, isSignedIn);
  const [maxPrice, setMaxPrice] = useState('');
  const [sameCenter, setSameCenter] = useState(false);
  const [maxResults, setMaxResults] = useState(10);
  const [data, setData] = useState<RecoveryOptions | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [closed, setClosed] = useState(false);
  const [slotMap, setSlotMap] = useState<Map<string, AvailableSlot>>(new Map());

  useEffect(() => {
    loadSlotMap()
      .then(setSlotMap)
      .catch(() => undefined);
  }, []);

  const centerId = context.field?.sportCenterId;
  const priceFilter = Number(maxPrice.replace(/[^\d]/g, '')) || undefined;

  useEffect(() => {
    if (!isSignedIn) return;
    const controller = new AbortController();
    const timer = setTimeout(() => {
      setError(null);
      recoveriesApi
        .options(id, { maxPrice: priceFilter, preferredSportCenterId: sameCenter ? centerId : undefined, maxResults }, controller.signal)
        .then(setData)
        .catch((e: Error) => {
          if (e.name === 'AbortError') return;
          // 404: the recovery does not exist or belongs to someone else; show it as not available.
          if (isOfferClosedError(e) || (e instanceof ApiError && e.status === 404)) setClosed(true);
          else setError(e.message);
        });
    }, 300);
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
  }, [id, isSignedIn, priceFilter, sameCenter, centerId, maxResults]);

  if (!isSignedIn) return <Navigate to={`/sign-in?redirect=${encodeURIComponent(`/recoveries/${id}`)}`} replace />;
  if (closed) return <RecoveryClosed bookingId={notification?.bookingId ?? booking?.id} />;

  const deadline = parseLocal(data?.expiresAt);
  const bookingId = notification?.bookingId ?? null;
  const originalFieldPrice = booking ? booking.totalPrice - booking.bookingServices.reduce((s, x) => s + x.price * x.quantity, 0) : null;

  function timesFor(ids: string[]) {
    const slots = ids
      .map((slotId) => slotMap.get(slotId))
      .filter((s): s is AvailableSlot => Boolean(s))
      .sort((a, b) => a.startTime.localeCompare(b.startTime));
    if (slots.length === 0) return '';
    const contiguous = slots.every((s, i) => i === 0 || s.startTime === slots[i - 1]!.endTime);
    return contiguous
      ? formatTimeRange(slots[0]!.startTime, slots[slots.length - 1]!.endTime)
      : slots.map((s) => formatTimeRange(s.startTime, s.endTime)).join(', ');
  }

  const selectClass =
    'w-full rounded border border-light-outline-variant bg-light-surface-container-lowest px-gutter-md py-2.5 font-body text-body-md text-light-on-surface focus:border-light-primary focus:ring-1 focus:ring-light-primary';

  return (
    <div className="min-h-screen flex flex-col max-w-3xl mx-auto bg-light-surface">
      <ContextHeader
        title="Replacement options"
        backTo={bookingId ? `/bookings/${bookingId}` : '/bookings'}
        backLabel="Back to booking detail"
        action={
          <span className="inline-flex items-center px-3 py-1 rounded-full bg-status-red-bg text-status-red-text font-label text-label-sm shrink-0">
            Recovery Required
          </span>
        }
      />
      <main className="flex-1 px-page-margin pt-gutter-lg pb-12 flex flex-col gap-gutter-lg">
        <section className="bg-light-surface-container-lowest rounded-md border border-status-red-bg shadow-sm p-gutter-lg flex flex-col gap-gutter-md">
          <div className="flex items-start gap-gutter-sm text-status-red-text">
            <Icon name="warning" className="text-title-lg shrink-0" />
            <div className="flex flex-col gap-1">
              <span className="font-title text-title-md">Field issue reported by owner</span>
              {notification?.message && <p className="font-body text-body-md text-light-on-surface-variant">{notification.message}</p>}
            </div>
          </div>
          {booking && (
            <div className="rounded bg-light-surface-container-low p-gutter-md flex flex-col gap-1">
              <span className="font-label text-label-sm text-light-on-surface-variant">Original booking {bookingReference(booking.id)}</span>
              <div className="font-label text-label-lg text-light-on-surface">
                {fieldLabel(context.field)} · {context.centerName}
              </div>
              <div className="font-body text-body-sm text-light-on-surface-variant tabular-nums">
                {[
                  booking.bookingDate ? formatDate(booking.bookingDate) : null,
                  slotRangeText(booking),
                  originalFieldPrice !== null ? formatMoney(originalFieldPrice) : null,
                ]
                  .filter(Boolean)
                  .join(' · ')}
              </div>
            </div>
          )}
          {deadline && (
            <div className="rounded bg-status-amber-bg text-status-amber-text px-gutter-md py-2 flex items-center justify-between gap-gutter-sm">
              <span className="font-label text-label-md">Please choose before</span>
              <span className="font-mono text-title-md tabular-nums">
                {formatClock(deadline)} {formatDate(deadline)}
              </span>
            </div>
          )}
        </section>

        <section className="grid grid-cols-3 gap-gutter-sm">
          <label className="flex flex-col gap-1.5">
            <span className="font-label text-label-md text-light-on-surface">Max price</span>
            <input
              type="text"
              inputMode="numeric"
              placeholder="Any"
              value={maxPrice}
              onChange={(e) => setMaxPrice(e.target.value.replace(/[^\d]/g, ''))}
              className={`${selectClass} tabular-nums`}
            />
          </label>
          <label className="flex flex-col gap-1.5">
            <span className="font-label text-label-md text-light-on-surface">Center</span>
            <select value={sameCenter ? 'same' : 'all'} onChange={(e) => setSameCenter(e.target.value === 'same')} className={selectClass}>
              <option value="all">All nearby</option>
              <option value="same" disabled={!centerId}>
                Same center
              </option>
            </select>
          </label>
          <label className="flex flex-col gap-1.5">
            <span className="font-label text-label-md text-light-on-surface">Results</span>
            <select value={maxResults} onChange={(e) => setMaxResults(Number(e.target.value))} className={selectClass}>
              <option value={10}>Max 10</option>
              <option value={5}>Max 5</option>
            </select>
          </label>
        </section>

        {error && <ErrorState message={error} />}
        {!error && !data && [0, 1].map((i) => <Skeleton key={i} className="h-40" />)}
        {data && data.options.length === 0 && (
          <EmptyState
            icon="search_off"
            title="No replacement options"
            message="Try a higher max price or all nearby centers, or reject all for a full refund."
          />
        )}

        {data && data.options.length > 0 && (
          <section className="flex flex-col gap-gutter-md">
            {data.options.map((option) => {
              const cheaper = option.priceDifference < 0;
              return (
                <article
                  key={option.optionId}
                  className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col gap-gutter-sm"
                >
                  <div className="flex items-start justify-between gap-gutter-md">
                    <div className="min-w-0">
                      <h2 className="font-title text-title-md text-light-on-surface">{option.fieldName}</h2>
                      <p className="font-body text-body-sm text-light-on-surface-variant truncate">{option.sportCenterName}</p>
                      {option.sportCenterAddress && (
                        <p className="font-body text-body-sm text-light-on-surface-variant truncate" title={option.sportCenterAddress}>
                          {option.sportCenterAddress}
                        </p>
                      )}
                    </div>
                    <span className="shrink-0 inline-flex items-center px-2.5 py-0.5 rounded-full bg-status-blue-bg text-status-blue-text font-label text-label-sm tabular-nums">
                      {option.score}% match
                    </span>
                  </div>
                  <div className="font-body text-body-md text-light-on-surface-variant tabular-nums">
                    {formatDate(option.bookingDate)}
                    {timesFor(option.timeSlotIds) ? ` · ${timesFor(option.timeSlotIds)}` : ''}
                  </div>
                  <div className="flex items-center justify-between gap-gutter-md flex-wrap">
                    <div className="flex items-center gap-gutter-sm flex-wrap">
                      <span className="font-headline text-title-lg text-light-on-surface tabular-nums">{formatMoney(option.price)}</span>
                      <span
                        className={`px-2.5 py-0.5 rounded-full font-label text-label-sm ${
                          cheaper ? 'bg-status-green-bg text-status-green-text' : 'bg-status-gray-bg text-status-gray-text'
                        }`}
                      >
                        {cheaper ? `${formatMoney(-option.priceDifference)} cheaper – difference refunded` : 'Same price'}
                      </span>
                    </div>
                    <Link to={`/recoveries/${id}/options/${option.optionId}`} state={{ option, bookingId, originalFieldPrice }} className={primaryButton}>
                      Choose this field
                    </Link>
                  </div>
                </article>
              );
            })}
          </section>
        )}

        <Link
          to={`/recoveries/${id}/reject`}
          className="w-full inline-flex items-center justify-center px-gutter-lg py-3 rounded border border-light-error text-light-error font-label text-label-lg hover:bg-light-error-container"
        >
          Reject all – cancel and get a 100% refund
        </Link>
      </main>
    </div>
  );
}
