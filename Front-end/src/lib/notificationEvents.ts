// The bell in the top bar and the Notifications page load their data separately.
// Whoever marks notifications as read announces it, so the other one reloads.
const EVENT = 'sm:notifications-changed';

export type NotificationSource = 'bell' | 'page';

export function announceNotificationsChanged(source: NotificationSource) {
  window.dispatchEvent(new CustomEvent<NotificationSource>(EVENT, { detail: source }));
}

/** Calls `handler` when the other view changed notifications. */
export function onNotificationsChanged(self: NotificationSource, handler: () => void) {
  const listener = (event: Event) => {
    if ((event as CustomEvent<NotificationSource>).detail !== self) handler();
  };
  window.addEventListener(EVENT, listener);
  return () => window.removeEventListener(EVENT, listener);
}

/**
 * Where a notification leads: its recovery offer, else its booking, else nowhere.
 * In the Owner Portal a booking opens in owner booking management instead.
 */
export function notificationTarget(item: { recoveryId?: string | null; bookingId?: string | null }, portal: 'player' | 'owner' | 'admin' = 'player') {
  if (portal === 'owner') return item.bookingId ? `/owner/bookings?booking=${item.bookingId}` : null;
  if (portal === 'admin') return item.bookingId ? '/admin/bookings' : null;
  if (item.recoveryId) return `/recoveries/${item.recoveryId}`;
  if (item.bookingId) return `/bookings/${item.bookingId}`;
  return null;
}
