import { notificationsApi } from '../api/endpoints';
import type { NotificationItem } from '../api/types';

/** The message RecoveryService returns once the offer is closed (deadline passed, booking cancelled or moved). */
export const OFFER_CLOSED_MESSAGE = 'The recovery offer has expired or is no longer available.';

/** Returned (as isSuccess = false) when the chosen option's slots were just taken. */
export const OPTION_UNAVAILABLE_MESSAGE = 'The selected option is no longer available. Please choose another option.';

export function isOfferClosedError(error: unknown) {
  return error instanceof Error && error.message === OFFER_CLOSED_MESSAGE;
}

const MAX_PAGES = 5;

/**
 * The recovery API returns neither the booking nor the owner's reason, and there is no
 * "recovery of this booking" lookup. The player's notifications carry both ids and the reason,
 * so the recovery screens find the matching notification (newest first, up to 250).
 */
export async function findRecoveryNotification(match: { recoveryId?: string; bookingId?: string }, signal?: AbortSignal) {
  for (let page = 1; page <= MAX_PAGES; page++) {
    const result = await notificationsApi.list(page, 50, signal);
    const found = result.notifications.find(
      (n: NotificationItem) =>
        n.recoveryId && (match.recoveryId ? n.recoveryId === match.recoveryId : n.bookingId === match.bookingId),
    );
    if (found || page >= result.totalPages) return found ?? null;
  }
  return null;
}

/** Recovery ExpiresAt is the first slot start in the server's local time. */
export function parseLocal(value: string | null | undefined) {
  if (!value) return null;
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? null : date;
}
