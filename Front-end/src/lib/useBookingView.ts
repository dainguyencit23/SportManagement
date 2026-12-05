import { useCallback, useEffect, useState } from 'react';
import { bookingsApi } from '../api/endpoints';
import type { BookingDetail } from '../api/types';
import { loadFieldContext, type FieldContext } from './bookingContext';
import { formatTimeRange } from './format';

/** A booking with its field and center names, for the booking-created and payment screens. */
export function useBookingView(bookingId: string, enabled: boolean) {
  const [booking, setBooking] = useState<BookingDetail | null>(null);
  const [context, setContext] = useState<FieldContext>({ field: null, centerName: '' });
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(
    async (signal?: AbortSignal) => {
      setError(null);
      try {
        const detail = await bookingsApi.get(bookingId, signal);
        setBooking(detail);
        setContext(await loadFieldContext(detail.fieldId));
      } catch (e) {
        if ((e as Error).name !== 'AbortError') setError((e as Error).message);
      }
    },
    [bookingId],
  );

  useEffect(() => {
    if (!enabled) return;
    const controller = new AbortController();
    load(controller.signal);
    return () => controller.abort();
  }, [enabled, load]);

  return { booking, context, error, reload: load };
}

/** Booking slots sorted by start time. */
export function sortedSlots(booking: BookingDetail) {
  return [...booking.bookingSlots].sort((a, b) => (a.startTime ?? '').localeCompare(b.startTime ?? ''));
}

/** When the first slot starts (local time). A Pending booking expires at that moment if it is still unpaid. */
export function firstSlotStart(booking: BookingDetail) {
  const first = sortedSlots(booking)[0];
  if (!booking.bookingDate || !first?.startTime) return null;
  const date = new Date(`${booking.bookingDate}T${first.startTime}`);
  return Number.isNaN(date.getTime()) ? null : date;
}

/** "18:00 – 20:00" when the slots are back to back, otherwise "18:00 – 19:00, 20:00 – 21:00". */
export function slotRangeText(booking: BookingDetail) {
  const slots = sortedSlots(booking).filter((s) => s.startTime && s.endTime);
  if (slots.length === 0) return '';
  const contiguous = slots.every((s, i) => i === 0 || s.startTime === slots[i - 1]!.endTime);
  if (contiguous) return formatTimeRange(slots[0]!.startTime!, slots[slots.length - 1]!.endTime!);
  return slots.map((s) => formatTimeRange(s.startTime!, s.endTime!)).join(', ');
}
