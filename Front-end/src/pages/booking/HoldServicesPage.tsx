import { useEffect, useMemo, useState } from 'react';
import { Link, Navigate, useNavigate, useParams } from 'react-router-dom';
import { bookingsApi, holdSlotsApi, servicesApi } from '../../api/endpoints';
import type { AvailableSlot, FieldResponse, HoldSlotResponse, ServiceResponse } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { SlotChip } from '../../components/BookingParts';
import ContextHeader from '../../components/ContextHeader';
import { FormAlert, outlineButton, primaryButton } from '../../components/Form';
import Icon from '../../components/Icon';
import { ErrorState, Skeleton } from '../../components/States';
import { fieldLabel, loadFieldContext, loadSlotMap, slotTimes } from '../../lib/bookingContext';
import { formatDate, formatMoney, formatTimeRange, parseUtc } from '../../lib/format';
import { formatCountdown, useCountdown } from '../../lib/useCountdown';

/** Stitch screen "hold_slots_add_services": the held slots, add-on services and the booking total. */
export default function HoldServicesPage() {
  const { holdId = '' } = useParams();
  const { isSignedIn } = useAuth();
  const navigate = useNavigate();
  const [hold, setHold] = useState<HoldSlotResponse | null>(null);
  const [missing, setMissing] = useState(false);
  const [field, setField] = useState<FieldResponse | null>(null);
  const [centerName, setCenterName] = useState('');
  const [slots, setSlots] = useState<AvailableSlot[]>([]);
  const [services, setServices] = useState<ServiceResponse[] | null>(null);
  const [quantities, setQuantities] = useState<Record<string, number>>({});
  const [error, setError] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [busy, setBusy] = useState<'confirm' | 'release' | null>(null);

  useEffect(() => {
    if (!isSignedIn) return;
    const controller = new AbortController();
    (async () => {
      try {
        const mine = await holdSlotsApi.mine(controller.signal);
        const found = mine.find((h) => h.holdSlotId === holdId);
        if (!found) {
          setMissing(true);
          return;
        }
        setHold(found);
        servicesApi
          .forField(found.fieldId, controller.signal)
          .then(setServices)
          .catch((e: Error) => {
            if (e.name !== 'AbortError') setServices([]);
          });
        const [context, slotMap] = await Promise.all([loadFieldContext(found.fieldId), loadSlotMap()]);
        setField(context.field);
        setCenterName(context.centerName);
        setSlots(slotTimes(found.timeSlotIds, slotMap));
      } catch (e) {
        if ((e as Error).name !== 'AbortError') setError((e as Error).message);
      }
    })();
    return () => controller.abort();
  }, [holdId, isSignedIn]);

  const secondsLeft = useCountdown(parseUtc(hold?.expiresAt));
  const expired = missing || (hold !== null && secondsLeft <= 0);

  const fieldPrice = (field?.pricePerSlot ?? 0) * (hold?.timeSlotIds.length ?? 0);
  const servicesTotal = useMemo(() => (services ?? []).reduce((sum, s) => sum + s.price * (quantities[s.id] ?? 0), 0), [services, quantities]);

  if (!isSignedIn) return <Navigate to={`/sign-in?redirect=${encodeURIComponent(`/booking/hold/${holdId}`)}`} replace />;

  function step(serviceId: string, delta: number) {
    setQuantities((current) => ({ ...current, [serviceId]: Math.min(20, Math.max(0, (current[serviceId] ?? 0) + delta)) }));
  }

  async function confirm() {
    if (!hold || expired) return;
    setBusy('confirm');
    setActionError(null);
    try {
      // Repeat each service id once per unit; the server totals prices itself.
      const serviceIds = Object.entries(quantities).flatMap(([id, qty]) => Array<string>(qty).fill(id));
      const booking = await bookingsApi.create({
        fieldId: hold.fieldId,
        bookingDate: hold.bookingDate,
        timeSlotIds: hold.timeSlotIds,
        serviceIds,
      });
      navigate(`/bookings/${booking.id}/created`, { replace: true });
    } catch (e) {
      setActionError((e as Error).message);
      setBusy(null);
    }
  }

  async function release() {
    if (!hold) return;
    setBusy('release');
    setActionError(null);
    try {
      await holdSlotsApi.release(hold.holdSlotId);
      navigate('/holds', { replace: true });
    } catch (e) {
      setActionError((e as Error).message);
      setBusy(null);
    }
  }

  const backTo = hold ? `/fields/${hold.fieldId}?date=${hold.bookingDate}` : '/holds';

  return (
    <div className="min-h-screen flex flex-col max-w-3xl mx-auto bg-light-surface">
      <ContextHeader title="Hold slots & add services" backTo={backTo} backLabel="Back to field detail" />
      <main className="flex-1 px-page-margin pt-gutter-lg pb-12 flex flex-col gap-gutter-lg">
        {error && <ErrorState message={error} />}

        {expired ? (
          <section role="alert" className="rounded-md bg-light-error-container text-light-on-error-container p-gutter-lg flex flex-col gap-gutter-sm">
            <div className="flex items-center gap-gutter-sm">
              <Icon name="timer_off" className="text-title-lg shrink-0" />
              <span className="font-title text-title-md">Your slot hold has expired (00:00)</span>
            </div>
            <p className="font-body text-body-md">These slots have been released. Return to the field page to select available slots again.</p>
            <Link
              to={hold ? backTo : '/'}
              className="self-start inline-flex items-center justify-center px-gutter-md py-2 rounded bg-light-error text-light-on-error font-label text-label-md"
            >
              Choose slots again
            </Link>
          </section>
        ) : (
          hold && (
            <section
              aria-live="polite"
              className="rounded-md bg-status-amber-bg text-status-amber-text px-gutter-lg py-3 flex items-center justify-between gap-gutter-md"
            >
              <div className="flex items-center gap-gutter-sm">
                <Icon name="timer" className="text-title-lg shrink-0" />
                <span className="font-label text-label-lg">Slots held for</span>
              </div>
              <span className="font-mono text-title-md tabular-nums" aria-label={`${formatCountdown(secondsLeft)} left`}>
                {formatCountdown(secondsLeft)}
              </span>
            </section>
          )
        )}

        {!error && !hold && !missing && <Skeleton className="h-40" />}

        {hold && (
          <>
            <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col gap-gutter-sm">
              <span className="font-label text-label-sm text-light-primary uppercase tracking-wide">Held booking summary</span>
              <h2 className="font-title text-title-md text-light-on-surface">{centerName || '—'}</h2>
              <div className="grid grid-cols-2 gap-y-2 gap-x-gutter-md pt-1">
                <div>
                  <div className="font-body text-body-sm text-light-on-surface-variant">Field</div>
                  <div className="font-label text-label-md text-light-on-surface">{fieldLabel(field)}</div>
                </div>
                <div>
                  <div className="font-body text-body-sm text-light-on-surface-variant">Date</div>
                  <div className="font-label text-label-md text-light-on-surface tabular-nums">{formatDate(hold.bookingDate)}</div>
                </div>
              </div>
              <div className="pt-1">
                <div className="font-body text-body-sm text-light-on-surface-variant mb-1">Time slots</div>
                <div className="flex flex-wrap gap-gutter-sm">
                  {slots.map((slot) => (
                    <SlotChip key={slot.slotId}>{formatTimeRange(slot.startTime, slot.endTime)}</SlotChip>
                  ))}
                </div>
              </div>
            </section>

            <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col gap-gutter-md">
              <div>
                <h2 className="font-title text-title-md text-light-on-surface">Add-on services</h2>
                <p className="font-body text-body-sm text-light-on-surface-variant">Optional equipment and refreshments for your match.</p>
              </div>
              {!services && <Skeleton className="h-32" />}
              {services && services.length === 0 && (
                <p className="font-body text-body-md text-light-on-surface-variant">This field offers no add-on services.</p>
              )}
              {services && services.length > 0 && (
                <div className="divide-y divide-light-surface-container-low">
                  {services.map((service) => {
                    const qty = quantities[service.id] ?? 0;
                    return (
                      <div key={service.id} className="py-3 flex items-center justify-between gap-gutter-md">
                        <div className="min-w-0">
                          <div className="font-label text-label-lg text-light-on-surface">{service.serviceName}</div>
                          <div className="font-body text-body-sm text-light-on-surface-variant tabular-nums">
                            {formatMoney(service.price)}
                            {service.description ? ` · ${service.description}` : ''}
                          </div>
                        </div>
                        <div className="flex items-center gap-gutter-sm">
                          <StepButton label={`Decrease ${service.serviceName}`} disabled={qty === 0 || expired} onClick={() => step(service.id, -1)}>
                            −
                          </StepButton>
                          <span className="w-6 text-center font-label text-label-lg tabular-nums" aria-live="polite">
                            {qty}
                          </span>
                          <StepButton label={`Increase ${service.serviceName}`} disabled={qty >= 20 || expired} onClick={() => step(service.id, 1)}>
                            +
                          </StepButton>
                        </div>
                      </div>
                    );
                  })}
                </div>
              )}
            </section>

            <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col gap-gutter-sm">
              <div className="flex items-center justify-between">
                <span className="font-body text-body-md text-light-on-surface-variant">
                  Field price ({hold.timeSlotIds.length} {hold.timeSlotIds.length === 1 ? 'slot' : 'slots'})
                </span>
                <span className="font-label text-label-lg text-light-on-surface tabular-nums">{formatMoney(fieldPrice)}</span>
              </div>
              <div className="flex items-center justify-between">
                <span className="font-body text-body-md text-light-on-surface-variant">Add-on services</span>
                <span className="font-label text-label-lg text-light-on-surface tabular-nums">{formatMoney(servicesTotal)}</span>
              </div>
              <div className="pt-gutter-sm border-t border-light-surface-variant flex items-center justify-between">
                <span className="font-title text-title-md text-light-on-surface">Estimated total</span>
                <span className="font-headline text-headline-md text-light-primary tabular-nums">{formatMoney(fieldPrice + servicesTotal)}</span>
              </div>
              <p className="font-body text-body-sm text-light-on-surface-variant">The final total is calculated by the server when you confirm.</p>
            </section>

            {actionError && <FormAlert>{actionError}</FormAlert>}

            <div className="grid grid-cols-2 gap-gutter-md">
              <button type="button" onClick={release} disabled={busy !== null || missing} className={`py-3 ${outlineButton}`}>
                {busy === 'release' ? 'Releasing…' : 'Release hold'}
              </button>
              <button type="button" onClick={confirm} disabled={busy !== null || expired} className={`py-3 ${primaryButton}`}>
                {busy === 'confirm' ? 'Creating booking…' : 'Confirm booking'}
              </button>
            </div>
          </>
        )}
      </main>
    </div>
  );
}

function StepButton({ label, disabled, onClick, children }: { label: string; disabled: boolean; onClick: () => void; children: string }) {
  return (
    <button
      type="button"
      aria-label={label}
      disabled={disabled}
      onClick={onClick}
      className="w-8 h-8 rounded border border-light-outline-variant bg-light-surface-container-lowest text-light-on-surface flex items-center justify-center hover:bg-light-surface-container-low disabled:opacity-40 disabled:cursor-not-allowed"
    >
      {children}
    </button>
  );
}
