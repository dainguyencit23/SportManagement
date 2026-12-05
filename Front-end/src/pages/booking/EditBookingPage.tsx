import { useEffect, useMemo, useState } from 'react';
import { Link, Navigate, useNavigate, useParams } from 'react-router-dom';
import { bookingsApi, fieldsApi } from '../../api/endpoints';
import { BookingStatus, type AvailableSlot, type FieldResponse } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { BookingStatusChip } from '../../components/BookingParts';
import ContextHeader from '../../components/ContextHeader';
import { FormAlert, primaryButton } from '../../components/Form';
import { ErrorState, Skeleton } from '../../components/States';
import { bookingReference, formatMoney, formatTimeRange, isPastSlot, todayIso } from '../../lib/format';
import { useBookingView } from '../../lib/useBookingView';

/** Stitch screen "edit_booking_pending": change field, date or slots of a Pending booking. */
export default function EditBookingPage() {
  const { id = '' } = useParams();
  const { isSignedIn } = useAuth();
  const navigate = useNavigate();
  const { booking, context, error, reload } = useBookingView(id, isSignedIn);
  const [fields, setFields] = useState<FieldResponse[]>([]);
  const [fieldId, setFieldId] = useState('');
  const [date, setDate] = useState('');
  const [selected, setSelected] = useState<string[]>([]);
  const [slots, setSlots] = useState<AvailableSlot[] | null>(null);
  const [slotError, setSlotError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [saveError, setSaveError] = useState<string | null>(null);

  const originalSlots = useMemo(() => booking?.bookingSlots.map((s) => s.slotId) ?? [], [booking]);

  // Start from the booking's current choice.
  useEffect(() => {
    if (!booking) return;
    setFieldId(booking.fieldId);
    setDate(booking.bookingDate ?? todayIso());
    setSelected(booking.bookingSlots.map((s) => s.slotId));
  }, [booking]);

  useEffect(() => {
    const centerId = context.field?.sportCenterId;
    if (!centerId) return;
    const controller = new AbortController();
    fieldsApi
      .byCenter(centerId, controller.signal)
      .then((page) => setFields(page.items.filter((f) => f.status === 'Active' || f.id === booking?.fieldId)))
      .catch(() => setFields(context.field ? [context.field] : []));
    return () => controller.abort();
  }, [context.field, booking?.fieldId]);

  const isOriginal = booking !== null && fieldId === booking.fieldId && date === booking.bookingDate;

  useEffect(() => {
    if (!fieldId || !date) return;
    const controller = new AbortController();
    setSlots(null);
    setSlotError(null);
    fieldsApi
      .availability(fieldId, date, controller.signal)
      .then((data) => setSlots(data.slots))
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setSlotError(e.message);
      });
    return () => controller.abort();
  }, [fieldId, date]);

  if (!isSignedIn) return <Navigate to={`/sign-in?redirect=${encodeURIComponent(`/bookings/${id}/edit`)}`} replace />;

  /** The booking's own slots show as taken in availability; they stay selectable on the original field and date. */
  function selectable(slot: AvailableSlot) {
    if (isPastSlot(date, slot.startTime)) return false;
    return slot.isAvailable || (isOriginal && originalSlots.includes(slot.slotId));
  }

  function changeField(value: string) {
    setFieldId(value);
    setSelected(booking && value === booking.fieldId && date === booking.bookingDate ? originalSlots : []);
  }

  function changeDate(value: string) {
    setDate(value);
    setSelected(booking && fieldId === booking.fieldId && value === booking.bookingDate ? originalSlots : []);
  }

  function toggle(slotId: string) {
    setSelected((current) => (current.includes(slotId) ? current.filter((s) => s !== slotId) : [...current, slotId]));
  }

  const field = fields.find((f) => f.id === fieldId) ?? (context.field?.id === fieldId ? context.field : null);
  const servicesTotal = booking?.bookingServices.reduce((sum, s) => sum + s.price * s.quantity, 0) ?? 0;
  const newTotal = (field?.pricePerSlot ?? 0) * selected.length + servicesTotal;
  const unchanged =
    isOriginal && selected.length === originalSlots.length && selected.every((s) => originalSlots.includes(s));

  async function save() {
    if (!booking || selected.length === 0) return;
    setBusy(true);
    setSaveError(null);
    try {
      await bookingsApi.update(booking.id, { fieldId, bookingDate: date, timeSlotIds: selected });
      navigate(`/bookings/${booking.id}`, { replace: true });
    } catch (e) {
      setSaveError((e as Error).message);
      setBusy(false);
    }
  }

  const inputClass =
    'w-full rounded border border-light-outline-variant bg-light-surface-container-lowest px-gutter-md py-2.5 font-body text-body-md text-light-on-surface focus:border-light-primary focus:ring-1 focus:ring-light-primary';

  return (
    <div className="min-h-screen flex flex-col max-w-3xl mx-auto bg-light-surface">
      <ContextHeader
        title={booking ? `Edit booking ${bookingReference(booking.id)}` : 'Edit booking'}
        backTo={`/bookings/${id}`}
        backLabel="Back to booking detail"
        action={booking && <BookingStatusChip status={booking.status} />}
      />
      <main className="flex-1 px-page-margin pt-gutter-lg pb-32 flex flex-col gap-gutter-lg">
        {error && <ErrorState message={error} onRetry={() => reload()} />}
        {!error && !booking && <Skeleton className="h-64" />}

        {booking && booking.status !== BookingStatus.Pending && (
          <FormAlert>
            Only Pending bookings can be edited.{' '}
            <Link to={`/bookings/${id}`} className="underline">
              Back to booking
            </Link>
          </FormAlert>
        )}

        {booking && booking.status === BookingStatus.Pending && (
          <>
            <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg grid grid-cols-1 sm:grid-cols-2 gap-gutter-md">
              <label className="flex flex-col gap-1.5">
                <span className="font-label text-label-md text-light-on-surface">Field</span>
                <select value={fieldId} onChange={(e) => changeField(e.target.value)} className={inputClass}>
                  {fields.map((f) => (
                    <option key={f.id} value={f.id}>
                      {f.fieldName} — {f.fieldType} ({formatMoney(f.pricePerSlot)}/slot)
                    </option>
                  ))}
                </select>
              </label>
              <label className="flex flex-col gap-1.5">
                <span className="font-label text-label-md text-light-on-surface">Date</span>
                <input type="date" min={todayIso()} value={date} onChange={(e) => e.target.value && changeDate(e.target.value)} className={`${inputClass} tabular-nums`} />
              </label>
            </section>

            <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col gap-gutter-md">
              <h2 className="font-title text-title-md text-light-on-surface">Select new time slots</h2>
              {slotError && <ErrorState message={slotError} />}
              {!slotError && !slots && <Skeleton className="h-40" />}
              {slots && (
                <div className="grid grid-cols-2 sm:grid-cols-3 gap-gutter-sm">
                  {slots.map((slot) => {
                    const on = selected.includes(slot.slotId);
                    const label = formatTimeRange(slot.startTime, slot.endTime);
                    if (!selectable(slot)) {
                      return (
                        <div
                          key={slot.slotId}
                          className="p-gutter-md rounded border border-light-surface-variant bg-status-gray-bg text-status-gray-text font-label text-label-md tabular-nums text-center line-through"
                          aria-label={`${label}, not available`}
                        >
                          {label}
                        </div>
                      );
                    }
                    return (
                      <button
                        key={slot.slotId}
                        type="button"
                        aria-pressed={on}
                        onClick={() => toggle(slot.slotId)}
                        className={`p-gutter-md rounded font-label text-label-md tabular-nums ${
                          on
                            ? 'border-2 border-light-primary bg-light-primary text-light-on-primary'
                            : 'border border-light-outline-variant bg-status-green-bg text-status-green-text hover:border-light-primary'
                        }`}
                      >
                        {label}
                      </button>
                    );
                  })}
                </div>
              )}
              {booking.bookingServices.length > 0 && (
                <p className="font-body text-body-sm text-light-on-surface-variant">Your add-on services stay the same ({formatMoney(servicesTotal)}).</p>
              )}
            </section>

            {saveError && <FormAlert>{saveError}</FormAlert>}
          </>
        )}
      </main>

      {booking && booking.status === BookingStatus.Pending && (
        <footer className="fixed bottom-0 inset-x-0 z-30 bg-light-surface-container-lowest border-t border-light-surface-variant shadow-sm">
          <div className="max-w-3xl mx-auto px-page-margin py-3 flex items-center justify-between gap-gutter-md">
            <div>
              <div className="font-label text-label-md text-light-on-surface-variant">New total (estimate)</div>
              <div className="font-headline text-headline-md text-light-primary tabular-nums">{formatMoney(newTotal)}</div>
            </div>
            <button type="button" onClick={save} disabled={busy || selected.length === 0 || unchanged} className={`px-gutter-xl py-3 ${primaryButton}`}>
              {busy ? 'Saving…' : 'Save changes'}
            </button>
          </div>
        </footer>
      )}
    </div>
  );
}
