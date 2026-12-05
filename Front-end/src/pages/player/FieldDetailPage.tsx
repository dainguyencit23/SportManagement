import { useEffect, useMemo, useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { fieldsApi, holdSlotsApi, sportCentersApi } from '../../api/endpoints';
import { useAuth } from '../../auth/AuthContext';
import type { AvailableSlot, FieldResponse } from '../../api/types';
import ContextHeader from '../../components/ContextHeader';
import Icon from '../../components/Icon';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { formatMoney, formatTime, formatTimeRange, isPastSlot, todayIso } from '../../lib/format';

/** Stitch screen "field_detail": pick one or more free hourly slots on a date. */
export default function FieldDetailPage() {
  const { id = '' } = useParams();
  const [searchParams, setSearchParams] = useSearchParams();
  const navigate = useNavigate();
  const { isSignedIn } = useAuth();
  const date = searchParams.get('date') || todayIso();

  const [field, setField] = useState<FieldResponse | null>(null);
  const [centerName, setCenterName] = useState<string>('');
  const [slots, setSlots] = useState<AvailableSlot[] | null>(null);
  const [selected, setSelected] = useState<string[]>(() => {
    const preselected = searchParams.get('slot');
    return preselected ? [preselected] : [];
  });
  const [error, setError] = useState<string | null>(null);
  const [slotError, setSlotError] = useState<string | null>(null);
  const [holdError, setHoldError] = useState<string | null>(null);
  const [holding, setHolding] = useState(false);
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setError(null);
    fieldsApi
      .get(id, controller.signal)
      .then(async (data) => {
        setField(data);
        const center = await sportCentersApi.get(data.sportCenterId, controller.signal).catch(() => null);
        setCenterName(center?.centerName ?? '');
      })
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [id]);

  useEffect(() => {
    const controller = new AbortController();
    setSlots(null);
    setSlotError(null);
    fieldsApi
      .availability(id, date, controller.signal)
      .then((data) => {
        setSlots(data.slots);
        // Drop selections that are no longer free on this date.
        setSelected((current) => current.filter((slotId) => data.slots.some((s) => s.slotId === slotId && s.isAvailable)));
      })
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setSlotError(e.message);
      });
    return () => controller.abort();
  }, [id, date, reloadKey]);

  const total = useMemo(() => (field ? field.pricePerSlot * selected.length : 0), [field, selected]);

  function toggle(slotId: string) {
    setSelected((current) => (current.includes(slotId) ? current.filter((s) => s !== slotId) : [...current, slotId]));
  }

  function changeDate(value: string) {
    const next = new URLSearchParams(searchParams);
    next.set('date', value);
    next.delete('slot');
    setSearchParams(next, { replace: true });
  }

  async function continueBooking() {
    if (!isSignedIn) {
      const back = `/fields/${id}?date=${date}${selected.length === 1 ? `&slot=${selected[0]}` : ''}`;
      navigate(`/sign-in?redirect=${encodeURIComponent(back)}`);
      return;
    }
    setHolding(true);
    setHoldError(null);
    try {
      // Hold the slots for 15 minutes (HoldSlot:DurationMinutes) while the player adds services.
      const hold = await holdSlotsApi.create(id, date, selected);
      navigate(`/booking/hold/${hold.holdSlotId}`);
    } catch (e) {
      setHoldError((e as Error).message);
      setReloadKey((k) => k + 1);
    } finally {
      setHolding(false);
    }
  }

  return (
    <div className="min-h-screen flex flex-col max-w-3xl mx-auto bg-light-surface">
      <ContextHeader
        title={field?.fieldName ?? 'Field'}
        backTo={field ? `/centers/${field.sportCenterId}` : undefined}
        backLabel="Back to sport center"
        subtitle={
          field &&
          centerName && (
            <Link to={`/centers/${field.sportCenterId}`} className="font-body text-body-sm text-light-primary hover:underline truncate block">
              {centerName}
            </Link>
          )
        }
      />

      <main className="flex-1 px-page-margin pt-gutter-lg pb-28 flex flex-col gap-gutter-lg">
        {error && <ErrorState message={error} />}
        {!error && !field && <Skeleton className="h-24" />}

        {field && (
          <Card className="flex items-center justify-between gap-gutter-md">
            <div className="flex flex-col gap-1">
              <span className="inline-flex self-start items-center px-2.5 py-0.5 rounded-full bg-status-green-bg text-status-green-text font-label text-label-sm">
                {field.fieldType}
              </span>
              <h2 className="font-headline text-headline-md text-light-on-surface">{field.fieldName}</h2>
              {centerName && <p className="font-body text-body-sm text-light-on-surface-variant">{centerName}</p>}
            </div>
            <div className="text-right shrink-0">
              <div className="font-headline text-headline-md text-light-primary tabular-nums">{formatMoney(field.pricePerSlot)}</div>
              <div className="font-body text-body-sm text-light-on-surface-variant">per hour</div>
            </div>
          </Card>
        )}

        <Card className="flex flex-wrap items-center justify-between gap-gutter-md">
          <div className="flex items-center gap-gutter-sm">
            <Icon name="calendar_today" className="text-title-lg text-light-primary" />
            <div>
              <div className="font-label text-label-md text-light-on-surface">Select date</div>
              <div className="font-body text-body-sm text-light-on-surface-variant">1-hour slots (06:00 – 23:00)</div>
            </div>
          </div>
          <input
            type="date"
            aria-label="Booking date"
            value={date}
            min={todayIso()}
            onChange={(e) => e.target.value && changeDate(e.target.value)}
            className="rounded border border-light-outline-variant bg-light-surface-container-lowest px-gutter-md py-2 font-body text-body-md text-light-on-surface tabular-nums focus:border-light-primary focus:ring-1 focus:ring-light-primary"
          />
        </Card>

        <section className="flex flex-col gap-gutter-sm">
          <div className="flex items-center justify-between">
            <h3 className="font-title text-title-md text-light-on-surface">Available time slots</h3>
            <span className="font-body text-body-sm text-light-on-surface-variant">Multi-select free slots</span>
          </div>

          {slotError && <ErrorState message={slotError} />}
          {!slotError && !slots && [0, 1, 2, 3].map((i) => <Skeleton key={i} className="h-14" />)}

          <div className="grid grid-cols-2 sm:grid-cols-3 gap-gutter-sm">
            {slots?.map((slot) =>
              slot.isAvailable ? (
                <SlotButton
                  key={slot.slotId}
                  slot={slot}
                  price={field?.pricePerSlot}
                  selected={selected.includes(slot.slotId)}
                  onToggle={() => toggle(slot.slotId)}
                />
              ) : (
                <div
                  key={slot.slotId}
                  className="rounded border border-light-outline-variant bg-light-surface-container-low p-gutter-md flex flex-col items-start gap-1 bg-[repeating-linear-gradient(-45deg,transparent,transparent_6px,rgba(21,24,29,0.08)_6px,rgba(21,24,29,0.08)_12px)]"
                >
                  <span className="font-display text-headline-lg text-light-on-surface tabular-nums line-through">{formatTime(slot.startTime)}</span>
                  <span className="font-body text-body-sm text-light-on-surface tabular-nums">{formatTimeRange(slot.startTime, slot.endTime)}</span>
                  <span className="mt-1 inline-flex items-center gap-1 font-label text-label-sm text-light-on-surface">
                    <span className="w-2 h-2 rounded-full bg-light-outline" aria-hidden="true" />
                    {isPastSlot(date, slot.startTime) ? 'Past' : 'Booked'}
                  </span>
                </div>
              ),
            )}
          </div>
        </section>
      </main>

      <footer className="fixed bottom-0 inset-x-0 z-30 bg-light-surface-container-lowest border-t border-light-surface-variant shadow-sm">
        {holdError && (
          <p role="alert" className="max-w-3xl mx-auto px-page-margin pt-2 font-body text-body-sm text-light-error">
            {holdError}
          </p>
        )}
        <div className="max-w-3xl mx-auto px-page-margin py-3 flex items-center justify-between gap-gutter-md">
          <div>
            <div className="font-label text-label-md text-light-on-surface-variant tabular-nums">
              {selected.length === 1 ? '1 slot selected' : `${selected.length} slots selected`}
            </div>
            <div className="font-headline text-headline-md text-light-primary tabular-nums">{formatMoney(total)}</div>
          </div>
          <button
            type="button"
            disabled={selected.length === 0 || holding}
            onClick={continueBooking}
            className="inline-flex items-center justify-center px-gutter-xl py-3 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:opacity-95 transition-colors duration-state-change disabled:opacity-50 disabled:cursor-not-allowed"
          >
            {holding ? 'Holding slots…' : 'Continue booking'}
          </button>
        </div>
      </footer>
    </div>
  );
}

function SlotButton({
  slot,
  price,
  selected,
  onToggle,
}: {
  slot: AvailableSlot;
  price?: number;
  selected: boolean;
  onToggle: () => void;
}) {
  // Scoreboard-style slot: large condensed hour, range below, price and state at the bottom.
  return (
    <button
      type="button"
      aria-pressed={selected}
      onClick={onToggle}
      className={`rounded border p-gutter-md flex flex-col items-start gap-1 text-left transition-colors duration-state-change ${
        selected
          ? 'border-light-primary bg-light-primary text-light-on-primary'
          : 'border-light-outline-variant bg-light-surface-container-lowest hover:border-light-primary'
      }`}
    >
      <span className="w-full flex items-center justify-between">
        <span className={`font-display text-headline-lg tabular-nums ${selected ? 'text-light-on-primary' : 'text-light-on-surface'}`}>
          {formatTime(slot.startTime)}
        </span>
        {selected && <Icon name="check_circle" className="text-title-md text-light-on-primary" />}
      </span>
      <span className={`font-body text-body-sm tabular-nums ${selected ? 'text-light-on-primary' : 'text-light-on-surface-variant'}`}>
        {formatTimeRange(slot.startTime, slot.endTime)}
      </span>
      <span className={`mt-1 font-label text-label-sm tabular-nums ${selected ? 'text-light-on-primary' : 'text-light-primary'}`}>
        {formatMoney(price)} · {selected ? 'Selected' : 'Free'}
      </span>
    </button>
  );
}
