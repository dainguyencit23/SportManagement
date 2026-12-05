import { useState } from 'react';
import { Link, Navigate, useParams } from 'react-router-dom';
import { paymentsApi } from '../../api/endpoints';
import { BookingStatus, PaymentMethod } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import ContextHeader from '../../components/ContextHeader';
import { FormAlert, primaryButton } from '../../components/Form';
import Icon from '../../components/Icon';
import { ErrorState, Skeleton } from '../../components/States';
import { bookingReference, formatDate, formatMoney } from '../../lib/format';
import { useBookingView } from '../../lib/useBookingView';
import { rememberPaymentBooking } from './paymentSession';

/** Stitch screen "payment": read-only amount, VNPay method, redirect to the gateway. */
export default function PaymentPage() {
  const { id = '' } = useParams();
  const { isSignedIn } = useAuth();
  const { booking, context, error, reload } = useBookingView(id, isSignedIn);
  const [busy, setBusy] = useState(false);
  const [payError, setPayError] = useState<string | null>(null);

  if (!isSignedIn) return <Navigate to={`/sign-in?redirect=${encodeURIComponent(`/bookings/${id}/pay`)}`} replace />;

  async function pay() {
    if (!booking) return;
    setBusy(true);
    setPayError(null);
    try {
      const result = await paymentsApi.create(booking.id, booking.totalPrice, PaymentMethod.VNPay);
      rememberPaymentBooking(booking.id);
      // Full-page redirect to the VNPay gateway (the Development mock is proxied through the dev server).
      window.location.assign(result.paymentUrl);
    } catch (e) {
      setPayError((e as Error).message);
      setBusy(false);
    }
  }

  const payable = booking?.status === BookingStatus.Pending;

  return (
    <div className="min-h-screen flex flex-col max-w-3xl mx-auto bg-light-surface">
      <ContextHeader title="Payment" backTo={`/bookings/${id}/created`} backLabel="Back to booking summary" />
      <main className="flex-1 px-page-margin pt-gutter-lg pb-12 flex flex-col gap-gutter-lg">
        {error && <ErrorState message={error} onRetry={() => reload()} />}
        {!error && !booking && <Skeleton className="h-64" />}

        {booking && (
          <>
            <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col items-center text-center gap-1">
              <span className="font-body text-body-sm text-light-on-surface-variant">
                Amount due for booking {bookingReference(booking.id)} (read-only)
              </span>
              <div className="font-display text-display-lg-mobile text-light-on-surface tabular-nums">{formatMoney(booking.totalPrice)}</div>
              <span className="font-body text-body-sm text-light-on-surface-variant">
                {[context.centerName, context.field?.fieldName, booking.bookingDate ? formatDate(booking.bookingDate) : null].filter(Boolean).join(' · ')}
              </span>
            </section>

            <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col gap-gutter-md">
              <h2 className="font-title text-title-md text-light-on-surface">Choose payment method</h2>
              <label className="rounded-md border-2 border-light-primary bg-light-primary-container p-gutter-md flex items-center gap-gutter-md cursor-pointer">
                <input type="radio" name="method" value="vnpay" checked readOnly className="text-light-primary focus:ring-light-primary" />
                <div className="flex-1 min-w-0">
                  <div className="font-title text-title-md text-light-on-primary-container">VNPay</div>
                  <div className="font-body text-body-sm text-light-on-primary-container">QR code, domestic ATM card, or VNPay wallet</div>
                </div>
                <span className="px-2.5 py-0.5 rounded-full bg-light-primary text-light-on-primary font-label text-label-sm">Default</span>
              </label>
              <div className="flex items-start gap-gutter-sm">
                <Icon name="verified_user" className="text-title-md text-light-primary shrink-0" />
                <p className="font-body text-body-sm text-light-on-surface-variant">
                  You will be redirected securely to the VNPay gateway to complete your payment.
                </p>
              </div>
            </section>

            {payError && <FormAlert>{payError}</FormAlert>}
            {!payable && (
              <FormAlert>
                This booking can no longer be paid. <Link to="/bookings" className="underline">View my bookings</Link>
              </FormAlert>
            )}

            <button type="button" onClick={pay} disabled={busy || !payable} className={`w-full py-3 ${primaryButton}`}>
              <Icon name="lock" className="text-title-md" />
              {busy ? 'Redirecting to VNPay…' : 'Pay now'}
            </button>
          </>
        )}
      </main>
    </div>
  );
}
