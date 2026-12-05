import { useEffect, useState } from 'react';
import { bookingsApi } from '../api/endpoints';
import type { BookingDetail, NotificationItem } from '../api/types';
import { loadFieldContext, type FieldContext } from './bookingContext';
import { findRecoveryNotification } from './recovery';

/** The original booking and the owner's message for a recovery, found through the player's notifications. */
export function useRecoveryContext(recoveryId: string, enabled: boolean) {
  const [notification, setNotification] = useState<NotificationItem | null | undefined>(undefined);
  const [booking, setBooking] = useState<BookingDetail | null>(null);
  const [context, setContext] = useState<FieldContext>({ field: null, centerName: '' });

  useEffect(() => {
    if (!enabled) return;
    const controller = new AbortController();
    (async () => {
      const found = await findRecoveryNotification({ recoveryId }, controller.signal).catch(() => null);
      setNotification(found);
      if (!found?.bookingId) return;
      const detail = await bookingsApi.get(found.bookingId, controller.signal);
      setBooking(detail);
      setContext(await loadFieldContext(detail.fieldId));
    })().catch(() => undefined);
    return () => controller.abort();
  }, [recoveryId, enabled]);

  return { notification, booking, context };
}
