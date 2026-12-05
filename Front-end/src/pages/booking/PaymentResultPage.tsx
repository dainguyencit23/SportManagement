import { useEffect, useState, type ReactNode } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { paymentsApi } from '../../api/endpoints';
import { PaymentStatus, type PaymentResponse } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { outlineButton, ctaButton } from '../../components/Form';
import Icon from '../../components/Icon';
import { QrMark, TearLine, Ticket, TicketStub } from '../../components/Ticket';
import { Skeleton } from '../../components/States';
import { bookingReference, formatDateTime, formatMoney, parseUtc } from '../../lib/format';
import { recallPaymentBooking } from './paymentSession';

type Result =
  | { state: 'loading' }
  | { state: 'success'; payment: PaymentResponse | null }
  | { state: 'failure'; message: string; bookingId: string | null };

/**
 * Stitch screen "payment_result". VNPay sends the browser here (PaymentGateway:ReturnUrl) with signed
 * vnp_* parameters. The API verifies them; the payment state itself is changed by the IPN callback.
 */
export default function PaymentResultPage() {
  const { search } = useLocation();
  const { isSignedIn } = useAuth();
  const [result, setResult] = useState<Result>({ state: 'loading' });

  useEffect(() => {
    const controller = new AbortController();
    (async () => {
      const fallbackBooking = recallPaymentBooking();
      try {
        const verified = await paymentsApi.verifyReturn(search, controller.signal);
        let payment: PaymentResponse | null = null;
        if (verified.paymentId && isSignedIn) {
          payment = await paymentsApi.get(verified.paymentId, controller.signal).catch(() => null);
        }
        // Trust the stored payment status when it is available; otherwise the verified return.
        const succeeded = payment ? payment.status === PaymentStatus.Succeeded : verified.success;
        if (succeeded) setResult({ state: 'success', payment });
        else
          setResult({
            state: 'failure',
            message: verified.message,
            bookingId: payment?.bookingId ?? fallbackBooking,
          });
      } catch (e) {
        if ((e as Error).name === 'AbortError') return;
        setResult({ state: 'failure', message: (e as Error).message, bookingId: fallbackBooking });
      }
    })();
    return () => controller.abort();
  }, [search, isSignedIn]);

  return (
    <main className="min-h-screen flex flex-col items-center justify-center px-page-margin py-gutter-xl bg-light-surface">
      <div className="w-full max-w-md">
        {result.state === 'loading' && <Skeleton className="h-80" />}
        {result.state === 'success' && <SuccessCard payment={result.payment} />}
        {result.state === 'failure' && <FailureCard bookingId={result.bookingId} />}
      </div>
    </main>
  );
}

function SuccessCard({ payment }: { payment: PaymentResponse | null }) {
  const paidAt = parseUtc(payment?.paidAt);
  return (
    <Ticket className="flex flex-col">
      <div className="bg-light-primary text-light-on-primary p-gutter-xl flex flex-col items-center text-center gap-gutter-sm">
        <span className="inline-flex items-center justify-center w-12 h-12 rounded-full bg-light-on-primary text-light-primary">
          <Icon name="check_circle" className="text-headline-lg" />
        </span>
        <h1 className="font-display text-display-lg-mobile uppercase tracking-wider text-light-on-primary">Payment succeeded</h1>
        <p className="font-body text-body-md text-light-on-primary opacity-90">Your booking is now confirmed.</p>
      </div>
      {payment && (
        <div className="p-gutter-lg flex flex-col">
          {payment.gatewayTransactionNo && (
            <Row label="Transaction number">
              <span className="font-mono text-mono-md">{payment.gatewayTransactionNo}</span>
            </Row>
          )}
          <Row label="Amount paid">
            <span className="font-headline text-headline-md text-light-primary">{formatMoney(payment.amount)}</span>
          </Row>
          {paidAt && (
            <Row label="Time">
              <span className="font-headline text-title-md">{formatDateTime(paidAt)}</span>
            </Row>
          )}
        </div>
      )}
      {payment && (
        <>
          <TearLine />
          <TicketStub>
            <div>
              <div className="font-label text-label-sm uppercase tracking-wider text-light-on-surface-variant">Booking code</div>
              <div className="font-mono text-mono-lg text-light-on-surface tabular-nums">{bookingReference(payment.bookingId)}</div>
              <div className="font-body text-body-sm text-light-on-surface-variant">Your check-in code is in the booking detail</div>
            </div>
            <QrMark className="text-light-on-surface" label="Check-in stub" />
          </TicketStub>
        </>
      )}
      <div className="p-gutter-lg flex flex-col gap-gutter-sm border-t border-light-outline-variant">
        <Link to={payment ? `/bookings/${payment.bookingId}` : '/bookings'} className={`w-full ${ctaButton}`}>
          {payment ? 'View booking' : 'View my bookings'}
        </Link>
        <Link to="/" className={`w-full ${outlineButton}`}>
          Back to home
        </Link>
      </div>
    </Ticket>
  );
}

function FailureCard({ bookingId }: { bookingId: string | null }) {
  return (
    <Ticket className="flex flex-col">
      <div className="bg-light-error text-light-on-error p-gutter-xl flex flex-col items-center text-center gap-gutter-sm">
        <span className="inline-flex items-center justify-center w-12 h-12 rounded-full bg-light-on-error text-light-error">
          <Icon name="cancel" className="text-headline-lg" />
        </span>
        <h1 className="font-display text-display-lg-mobile uppercase tracking-wider text-light-on-error">Payment failed</h1>
        <p className="font-body text-body-md text-light-on-error opacity-90">
          Your VNPay transaction could not be completed or was cancelled. Your booking stays Pending until its first slot starts.
        </p>
      </div>
      <div className="p-gutter-lg flex flex-col gap-gutter-sm">
        {bookingId && (
          <Link to={`/bookings/${bookingId}/pay`} className={`w-full ${ctaButton}`}>
            Try again
          </Link>
        )}
        <Link to="/" className={`w-full ${outlineButton}`}>
          Back to home
        </Link>
      </div>
    </Ticket>
  );
}

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex items-center justify-between gap-gutter-md py-1.5 border-b border-light-outline-variant last:border-b-0">
      <span className="font-body text-body-sm text-light-on-surface-variant">{label}</span>
      <span className="text-light-on-surface tabular-nums text-right">{children}</span>
    </div>
  );
}
