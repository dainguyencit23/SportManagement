// The VNPay return URL carries only the payment reference, so the booking being paid is remembered
// for the result screen's "Try again" button when the payment cannot be loaded.
const KEY = 'sm.payingBooking';

export function rememberPaymentBooking(bookingId: string) {
  try {
    sessionStorage.setItem(KEY, bookingId);
  } catch {
    // Ignore blocked storage.
  }
}

export function recallPaymentBooking() {
  try {
    return sessionStorage.getItem(KEY);
  } catch {
    return null;
  }
}
