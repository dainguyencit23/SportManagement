import { Link, Navigate, useParams } from 'react-router-dom';
import { BookingStatus } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { BookingStatusChip, SummaryRow } from '../../components/BookingParts';
import ContextHeader from '../../components/ContextHeader';
import { ctaButton, primaryButton } from '../../components/Form';
import { QrMark, TearLine, Ticket, TicketHeader, TicketStub } from '../../components/Ticket';
import Icon from '../../components/Icon';
import { ErrorState, Skeleton } from '../../components/States';
import { fieldLabel } from '../../lib/bookingContext';
import { bookingReference, formatDate, formatDateTime, formatMoney, formatTimeRange } from '../../lib/format';
import { firstSlotStart, sortedSlots, useBookingView } from '../../lib/useBookingView';

/** Stitch screen "booking_created_awaiting_payment". */
export default function BookingCreatedPage() {
  const { id = '' } = useParams();
  const { isSignedIn } = useAuth();
  const { booking, context, error, reload } = useBookingView(id, isSignedIn);

  if (!isSignedIn) return <Navigate to={`/sign-in?redirect=${encodeURIComponent(`/bookings/${id}/created`)}`} replace />;

  const servicesTotal = booking?.bookingServices.reduce((sum, s) => sum + s.price * s.quantity, 0) ?? 0;
  const deadline = booking ? firstSlotStart(booking) : null;
  const pending = booking?.status === BookingStatus.Pending;

  return (
    <div className="min-h-screen flex flex-col max-w-3xl mx-auto bg-light-surface">
      <ContextHeader title="Booking created" backTo="/" backLabel="Back to home" />
      <main className="flex-1 px-page-margin pt-gutter-lg pb-12 flex flex-col gap-gutter-lg">
        {error && <ErrorState message={error} onRetry={() => reload()} />}
        {!error && !booking && [0, 1].map((i) => <Skeleton key={i} className="h-40" />)}

        {booking && (
          <>
            <Ticket>
              <TicketHeader code={bookingReference(booking.id)} status={<BookingStatusChip status={booking.status} onDark />} />
              {pending && deadline && (
                // ASSUMPTION: The backend expires an unpaid Pending booking when its first slot starts, and each
                // VNPay link is valid for 15 minutes (Payment:PaymentExpiryMinutes), so the deadline shown is the slot start.
                <div className="bg-status-amber-bg text-status-amber-text px-gutter-lg py-3 flex items-center justify-between gap-gutter-sm border-b border-light-outline-variant">
                  <div className="flex items-center gap-gutter-sm">
                    <Icon name="schedule" className="text-title-md shrink-0" />
                    <span className="font-label text-label-md">Pay before</span>
                  </div>
                  <span className="font-mono text-mono-md tabular-nums">{formatDateTime(deadline)}</span>
                </div>
              )}
              <div className="p-gutter-lg flex flex-col">
                <h2 className="font-title text-title-md uppercase tracking-wider text-light-on-surface mb-1">Booking summary</h2>
                <SummaryRow label="Center">{context.centerName || '—'}</SummaryRow>
                <SummaryRow label="Field">{fieldLabel(context.field)}</SummaryRow>
                <SummaryRow label="Date">
                  <span className="font-headline text-title-md">{booking.bookingDate ? formatDate(booking.bookingDate) : '—'}</span>
                </SummaryRow>
                <SummaryRow label="Time slots">
                  <span className="font-headline text-title-md">
                    {sortedSlots(booking)
                      .filter((s) => s.startTime && s.endTime)
                      .map((s) => formatTimeRange(s.startTime!, s.endTime!))
                      .join(', ')}
                  </span>
                </SummaryRow>
                <SummaryRow label="Add-on services">
                  {booking.bookingServices.length === 0
                    ? 'None'
                    : `${booking.bookingServices.map((s) => `${s.quantity}× ${s.serviceName}`).join(', ')} (${formatMoney(servicesTotal)})`}
                </SummaryRow>
              </div>
              <TearLine />
              <TicketStub>
                <div>
                  <div className="font-label text-label-sm uppercase tracking-wider text-light-on-surface-variant">{pending ? 'Total amount due' : 'Total amount'}</div>
                  <div className="font-display text-display-lg-mobile text-light-primary tabular-nums">{formatMoney(booking.totalPrice)}</div>
                  {pending && <div className="font-body text-body-sm text-light-on-surface-variant">The check-in code unlocks after VNPay payment</div>}
                </div>
                <QrMark className="text-light-on-surface-variant" label="Check-in stub" />
              </TicketStub>
            </Ticket>

            {pending ? (
              <Link to={`/bookings/${booking.id}/pay`} className={`w-full py-3 ${ctaButton}`}>
                <Icon name="payments" className="text-title-md" />
                Pay with VNPay
              </Link>
            ) : (
              <Link to="/bookings" className={`w-full py-3 ${primaryButton}`}>
                View my bookings
              </Link>
            )}
          </>
        )}
      </main>
    </div>
  );
}
