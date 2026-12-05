import { useEffect, useState } from 'react';
import { Link, Navigate, useLocation, useParams } from 'react-router-dom';
import { ApiError } from '../../api/client';
import { recoveriesApi } from '../../api/endpoints';
import type { AvailableSlot, RecoveryOption } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { outlineButton, primaryButton } from '../../components/Form';
import Icon from '../../components/Icon';
import RecoveryClosed from '../../components/RecoveryClosed';
import { ErrorState, Skeleton } from '../../components/States';
import { fieldLabel, loadSlotMap } from '../../lib/bookingContext';
import { formatDate, formatMoney, formatTimeRange } from '../../lib/format';
import { OPTION_UNAVAILABLE_MESSAGE, isOfferClosedError } from '../../lib/recovery';
import { useRecoveryContext } from '../../lib/useRecoveryContext';

interface LinkState {
  option?: RecoveryOption;
  bookingId?: string | null;
  originalFieldPrice?: number | null;
}

type View = 'confirm' | 'success' | 'unavailable' | 'closed';

/** Stitch screen "confirm_replacement_option": confirm, success, or option no longer available. */
export default function ConfirmOptionPage() {
  const { id = '', optionId = '' } = useParams();
  const { isSignedIn } = useAuth();
  const state = (useLocation().state ?? {}) as LinkState;
  const { notification, booking, context } = useRecoveryContext(id, isSignedIn);
  const [option, setOption] = useState<RecoveryOption | null>(state.option?.optionId === optionId ? state.option : null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [view, setView] = useState<View>('confirm');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [refunded, setRefunded] = useState(0);
  const [slotMap, setSlotMap] = useState<Map<string, AvailableSlot>>(new Map());

  useEffect(() => {
    loadSlotMap().then(setSlotMap).catch(() => undefined);
  }, []);

  // Opened directly (no link state): look the option up again.
  useEffect(() => {
    if (option || !isSignedIn) return;
    const controller = new AbortController();
    recoveriesApi
      .options(id, { maxResults: 10 }, controller.signal)
      .then((data) => {
        const found = data.options.find((o) => o.optionId === optionId);
        if (found) setOption(found);
        else setView('unavailable');
      })
      .catch((e: Error) => {
        if (e.name === 'AbortError') return;
        if (isOfferClosedError(e) || (e instanceof ApiError && e.status === 404)) setView('closed');
        else setLoadError(e.message);
      });
    return () => controller.abort();
  }, [id, optionId, option, isSignedIn]);

  if (!isSignedIn) return <Navigate to={`/sign-in?redirect=${encodeURIComponent(`/recoveries/${id}`)}`} replace />;

  const bookingId = state.bookingId ?? notification?.bookingId ?? booking?.id ?? null;
  if (view === 'closed') return <RecoveryClosed bookingId={bookingId} />;

  const originalPrice =
    state.originalFieldPrice ?? (booking ? booking.totalPrice - booking.bookingServices.reduce((s, x) => s + x.price * x.quantity, 0) : null);
  const refund = option ? Math.max(0, -option.priceDifference) : 0;

  const times = option
    ? option.timeSlotIds
        .map((slotId) => slotMap.get(slotId))
        .filter((s): s is AvailableSlot => Boolean(s))
        .sort((a, b) => a.startTime.localeCompare(b.startTime))
    : [];
  const timeText =
    times.length === 0
      ? ''
      : times.every((s, i) => i === 0 || s.startTime === times[i - 1]!.endTime)
        ? formatTimeRange(times[0]!.startTime, times[times.length - 1]!.endTime)
        : times.map((s) => formatTimeRange(s.startTime, s.endTime)).join(', ');
  const destinationLine = option ? [formatDate(option.bookingDate), timeText, formatMoney(option.price)].filter(Boolean).join(' · ') : '';

  async function confirm() {
    if (!option) return;
    setBusy(true);
    setError(null);
    try {
      const result = await recoveriesApi.accept(id, option.optionId);
      // A taken slot comes back as 200 with isSuccess = false (the option is then marked unavailable).
      if (!result.isSuccess) {
        if (result.message === OPTION_UNAVAILABLE_MESSAGE) setView('unavailable');
        else setError(result.message);
        return;
      }
      setRefunded(result.priceDifference && result.priceDifference.difference < 0 ? -result.priceDifference.difference : refund);
      setView('success');
    } catch (e) {
      if (isOfferClosedError(e)) setView('closed');
      // "Recovery option not found" (404).
      else if (e instanceof ApiError && e.status === 404) setView('unavailable');
      else setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  const card = 'w-full max-w-md bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-md p-gutter-xl flex flex-col gap-gutter-lg';

  return (
    <main className="min-h-screen flex flex-col items-center justify-center px-page-margin py-gutter-xl bg-light-surface">
      {loadError && <ErrorState message={loadError} />}
      {!loadError && view === 'confirm' && !option && <Skeleton className="w-full max-w-md h-80" />}

      {view === 'confirm' && option && (
        <section className={card}>
          <h1 className="font-headline text-headline-md text-light-on-surface">Confirm field move</h1>
          <div className="flex flex-col gap-gutter-sm">
            <div className="rounded bg-light-surface-container-low p-gutter-md">
              <div className="font-label text-label-sm text-light-on-surface-variant">Moving from</div>
              <div className="font-label text-label-lg text-light-on-surface">
                {[context.field?.fieldName ?? fieldLabel(null), context.centerName].filter(Boolean).join(' · ')}
                {originalPrice !== null ? ` (${formatMoney(originalPrice)})` : ''}
              </div>
            </div>
            <div className="flex justify-center text-light-on-surface-variant">
              <Icon name="arrow_downward" className="text-title-lg" />
            </div>
            <div className="rounded border border-light-primary bg-light-primary-container p-gutter-md">
              <div className="font-label text-label-sm text-light-on-primary-container">Moving to</div>
              <div className="font-label text-label-lg text-light-on-primary-container">
                {option.fieldName} · {option.sportCenterName}
              </div>
              <div className="font-body text-body-sm text-light-on-primary-container tabular-nums">{destinationLine}</div>
            </div>
          </div>
          <div className="flex items-center justify-between">
            <span className="font-label text-label-lg text-light-on-surface">Price-difference refund</span>
            <span className="font-headline text-title-lg text-status-green-text tabular-nums">{formatMoney(refund)}</span>
          </div>
          {error && <ErrorState message={error} />}
          <div className="grid grid-cols-2 gap-gutter-md">
            <Link to={`/recoveries/${id}`} className={`py-3 ${outlineButton}`}>
              Back
            </Link>
            <button type="button" onClick={confirm} disabled={busy} className={`py-3 ${primaryButton}`}>
              {busy ? 'Moving…' : 'Confirm move'}
            </button>
          </div>
        </section>
      )}

      {view === 'success' && option && (
        <section className={`${card} items-center text-center`}>
          <span className="inline-flex items-center justify-center w-16 h-16 rounded-full bg-status-green-bg text-status-green-text">
            <Icon name="check_circle" filled className="text-display-lg-mobile" />
          </span>
          <h2 className="font-headline text-headline-md text-light-on-surface text-balance">Your booking has been moved to the new field</h2>
          <div>
            <div className="font-label text-label-lg text-light-on-surface">
              {option.fieldName} · {option.sportCenterName}
            </div>
            <div className="font-body text-body-sm text-light-on-surface-variant tabular-nums">{destinationLine}</div>
          </div>
          {refunded > 0 && (
            <div className="px-gutter-md py-2 rounded bg-status-green-bg text-status-green-text font-label text-label-md tabular-nums">
              {formatMoney(refunded)} refund initiated
            </div>
          )}
          <Link to={bookingId ? `/bookings/${bookingId}` : '/bookings'} className={`w-full ${primaryButton}`}>
            View updated booking
          </Link>
        </section>
      )}

      {view === 'unavailable' && (
        <section className={`${card} items-center text-center`}>
          <span className="inline-flex items-center justify-center w-16 h-16 rounded-full bg-light-error-container text-light-error">
            <Icon name="error" filled className="text-display-lg-mobile" />
          </span>
          <h2 className="font-headline text-headline-md text-light-on-surface text-balance">This option is no longer available, please choose another one</h2>
          <p className="font-body text-body-md text-light-on-surface-variant">
            Another player just booked this slot. Return to replacement options to pick another field.
          </p>
          <Link to={`/recoveries/${id}`} className={`w-full ${primaryButton}`}>
            Choose another option
          </Link>
        </section>
      )}
    </main>
  );
}
