import { useEffect, useState } from 'react';
import { Link, Navigate, useParams } from 'react-router-dom';
import { refundsApi } from '../../api/endpoints';
import { BookingStatus, PaymentStatus, type BookingDetail, type RefundDetail } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { BookingStatusChip } from '../../components/BookingParts';
import ContextHeader from '../../components/ContextHeader';
import { outlineButton, primaryButton } from '../../components/Form';
import Icon from '../../components/Icon';
import { QrMark, TearLine, Ticket, TicketStub } from '../../components/Ticket';
import { ErrorState, Skeleton } from '../../components/States';
import { PaymentStatusChip, RefundStatusChip } from '../../components/StatusChips';
import { fieldLabel } from '../../lib/bookingContext';
import { findRecoveryNotification } from '../../lib/recovery';
import { bookingReference, formatDate, formatDateTime, formatMoney, formatTimeRange, parseUtc } from '../../lib/format';
import { sortedSlots, useBookingView } from '../../lib/useBookingView';

/** Stitch screen "booking_detail". */
export default function BookingDetailPage() {
  const { id = '' } = useParams();
  const { isSignedIn } = useAuth();
  const { booking, context, error, reload } = useBookingView(id, isSignedIn);
  const [refunds, setRefunds] = useState<RefundDetail[] | null>(null);
  const [recoveryId, setRecoveryId] = useState<string | null>(null);

  // The API has no "recovery of this booking" lookup; the recovery notification carries its id.
  useEffect(() => {
    if (!isSignedIn || booking?.status !== BookingStatus.RecoveryRequired) return;
    const controller = new AbortController();
    findRecoveryNotification({ bookingId: id }, controller.signal)
      .then((n) => setRecoveryId(n?.recoveryId ?? null))
      .catch(() => undefined);
    return () => controller.abort();
  }, [id, isSignedIn, booking?.status]);

  useEffect(() => {
    if (!isSignedIn) return;
    const controller = new AbortController();
    refundsApi
      .byBooking(id, controller.signal)
      .then(setRefunds)
      .catch(() => setRefunds([]));
    return () => controller.abort();
  }, [id, isSignedIn]);

  if (!isSignedIn) return <Navigate to={`/sign-in?redirect=${encodeURIComponent(`/bookings/${id}`)}`} replace />;

  return (
    <div className="min-h-screen flex flex-col max-w-3xl mx-auto bg-light-surface">
      <ContextHeader
        title={booking ? `Booking ${bookingReference(booking.id)}` : 'Booking'}
        backTo="/bookings"
        backLabel="Back to My Bookings"
        action={booking && <BookingStatusChip status={booking.status} />}
      />
      <main className="flex-1 px-page-margin pt-gutter-lg pb-12 flex flex-col gap-gutter-lg">
        {error && <ErrorState message={error} onRetry={() => reload()} />}
        {!error && !booking && [0, 1, 2].map((i) => <Skeleton key={i} className="h-36" />)}

        {booking && (
          <>
            {booking.status === BookingStatus.RecoveryRequired && (
              <section className="rounded-md bg-accent-clay text-on-accent-clay p-gutter-md flex items-center justify-between gap-gutter-md">
                <div className="flex items-center gap-gutter-sm">
                  <Icon name="warning" className="text-title-lg shrink-0" />
                  <span className="font-label text-label-md">Your field has an issue – see replacement options</span>
                </div>
                <Link to={recoveryId ? `/recoveries/${recoveryId}` : '/notifications'} className="shrink-0 px-gutter-md py-1.5 rounded bg-light-surface-container-lowest text-light-on-surface font-label text-label-sm">
                  View
                </Link>
              </section>
            )}

            <InfoCard booking={booking} centerName={context.centerName} fieldName={fieldLabel(context.field)} />

            <Timeline booking={booking} />

            <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col gap-gutter-md">
              <h2 className="font-title text-title-md uppercase tracking-wider text-light-on-surface">Payments &amp; refunds</h2>
              {booking.payments.length === 0 ? (
                <p className="font-body text-body-md text-light-on-surface-variant">No payments yet.</p>
              ) : (
                <div className="flex flex-col divide-y divide-light-surface-container-low">
                  {booking.payments.map((payment) => {
                    const when = parseUtc(payment.paidAt ?? payment.createdAt);
                    return (
                      <div key={payment.id} className="py-2 flex items-center justify-between gap-gutter-md">
                        <div className="min-w-0">
                          <div className="flex items-center gap-gutter-sm">
                            <span className="font-label text-label-lg text-light-on-surface">VNPay</span>
                            <PaymentStatusChip status={payment.status} />
                          </div>
                          <div className="font-body text-body-sm text-light-on-surface-variant tabular-nums truncate">
                            {[payment.gatewayTransactionNo, when ? formatDateTime(when) : null].filter(Boolean).join(' · ')}
                          </div>
                        </div>
                        <span className="font-label text-label-lg text-light-on-surface tabular-nums whitespace-nowrap">{formatMoney(payment.amount)}</span>
                      </div>
                    );
                  })}
                </div>
              )}
              <div className="pt-gutter-sm border-t border-light-surface-variant">
                {!refunds ? (
                  <Skeleton className="h-6" />
                ) : refunds.length === 0 ? (
                  <p className="font-body text-body-sm text-light-on-surface-variant">Refunds: No refunds requested for this booking.</p>
                ) : (
                  <div className="flex flex-col gap-gutter-sm">
                    <span className="font-label text-label-md text-light-on-surface">Refunds</span>
                    {refunds.map((refund) => (
                      <div key={refund.refundId} className="flex items-center justify-between gap-gutter-md">
                        <div className="flex items-center gap-gutter-sm">
                          <RefundStatusChip status={refund.status} />
                          <span className="font-body text-body-sm text-light-on-surface-variant tabular-nums">
                            {formatDate(parseUtc(refund.createdAt) ?? refund.createdAt)}
                          </span>
                        </div>
                        <span className="font-label text-label-lg text-light-on-surface tabular-nums">+{formatMoney(refund.amount)}</span>
                      </div>
                    ))}
                  </div>
                )}
              </div>
            </section>

            <Actions booking={booking} />
          </>
        )}
      </main>
    </div>
  );
}

function Timeline({ booking }: { booking: BookingDetail }) {
  const created = parseUtc(booking.createdAt);
  const paid = booking.payments.find((p) => p.status === PaymentStatus.Succeeded);
  const paidAt = parseUtc(paid?.paidAt);
  // CancelledAt is saved with the server's local clock (DateTime.Now), unlike the other UTC timestamps.
  const cancelledAt = booking.cancelledAt ? new Date(booking.cancelledAt) : null;

  const steps: { label: string; time?: Date | null; done: boolean; tone?: 'error' }[] = [
    { label: 'Booking created (Pending)', time: created, done: true },
    { label: paid ? 'VNPay payment succeeded' : 'Waiting for payment', time: paidAt, done: Boolean(paid) },
  ];
  if (booking.status === BookingStatus.Cancelled) steps.push({ label: 'Booking cancelled', time: cancelledAt, done: true, tone: 'error' });
  else if (booking.status === BookingStatus.Expired) steps.push({ label: 'Expired without payment', done: true, tone: 'error' });
  else if (booking.status === BookingStatus.NoShow) steps.push({ label: 'Marked as no-show', done: true, tone: 'error' });
  else if (booking.status === BookingStatus.RecoveryRequired) steps.push({ label: 'Field issue reported – recovery needed', done: true, tone: 'error' });
  else steps.push({ label: booking.status === BookingStatus.Completed ? 'Match completed' : 'Check-in at center', done: booking.status === BookingStatus.Completed });

  return (
    <section className="flex flex-col gap-gutter-sm pb-gutter-md border-b border-light-outline-variant">
      <h2 className="font-title text-title-md uppercase tracking-wider text-light-on-surface">Status timeline</h2>
      <ol className="flex flex-col gap-2 divide-y divide-light-outline-variant">
        {steps.map((step) => (
          <li key={step.label} className="pt-2 flex items-center justify-between gap-gutter-md">
            <span className={`flex items-center gap-gutter-sm font-body text-body-md ${step.done ? 'text-light-on-surface' : 'text-light-on-surface-variant'}`}>
              <span
                className={`w-2.5 h-2.5 rounded-full shrink-0 ${
                  step.tone === 'error' ? 'bg-light-error' : step.done ? 'bg-light-primary' : 'border-2 border-light-outline-variant'
                }`}
              />
              {step.label}
            </span>
            {step.time && <span className="font-body text-body-sm text-light-on-surface-variant tabular-nums shrink-0">{formatDateTime(step.time)}</span>}
          </li>
        ))}
      </ol>
      {booking.cancellationReason && (
        <p className="font-body text-body-sm text-light-on-surface-variant">Reason: {booking.cancellationReason}</p>
      )}
    </section>
  );
}

function InfoCard({ booking, centerName, fieldName }: { booking: BookingDetail; centerName: string; fieldName: string }) {
  const showCode = (booking.status === BookingStatus.Confirmed || booking.status === BookingStatus.RecoveryRequired) && booking.checkInCode;
  return (
    <Ticket>
      <div className="bg-light-primary text-light-on-primary px-gutter-lg py-gutter-md flex items-center justify-between gap-gutter-md">
        <div className="min-w-0">
          <h2 className="font-label text-label-lg text-light-on-primary">{fieldName}</h2>
          <p className="font-body text-body-sm text-light-on-primary opacity-90 tabular-nums">
            {[centerName, booking.bookingDate ? formatDate(booking.bookingDate) : null].filter(Boolean).join(' · ')}
          </p>
        </div>
        <div className="text-right shrink-0 whitespace-nowrap">
          <div className="font-label text-label-sm uppercase tracking-wider opacity-80">Total</div>
          <div className="font-headline text-headline-md text-light-on-primary tabular-nums">{formatMoney(booking.totalPrice)}</div>
        </div>
      </div>
      <div className="p-gutter-lg flex flex-col gap-gutter-md">
        <div className="flex flex-wrap gap-gutter-sm">
          {sortedSlots(booking)
            .filter((s) => s.startTime && s.endTime)
            .map((s) => (
              <span key={s.id} className="px-3 py-1 rounded bg-light-primary text-light-on-primary font-headline text-title-md tabular-nums">
                {formatTimeRange(s.startTime!, s.endTime!)}
              </span>
            ))}
        </div>
        {booking.bookingServices.length > 0 && (
          <div className="pt-gutter-sm border-t border-light-outline-variant flex flex-col gap-1.5">
            <div className="font-label text-label-md uppercase tracking-wider text-light-on-surface-variant">Add-on services</div>
            {booking.bookingServices.map((s) => (
              <div key={s.id} className="flex items-center justify-between font-body text-body-sm text-light-on-surface tabular-nums">
                <span>
                  {s.serviceName} × {s.quantity}
                </span>
                <span>{formatMoney(s.price * s.quantity)}</span>
              </div>
            ))}
          </div>
        )}
      </div>
      {showCode && (
        <>
          <TearLine />
          <TicketStub>
            <div className="flex flex-col gap-1">
              <span className="font-label text-label-sm text-light-primary uppercase tracking-wider">Check-in code</span>
              <div className="font-mono text-mono-lg text-light-on-surface tracking-wider tabular-nums select-all">{booking.checkInCode}</div>
              <p className="font-body text-body-sm text-light-on-surface-variant">Show this code at the center reception desk.</p>
            </div>
            <QrMark className="text-light-on-surface" label="Check-in stub" />
          </TicketStub>
        </>
      )}
    </Ticket>
  );
}

function Actions({ booking }: { booking: BookingDetail }) {
  const actions: { to: string; label: string; primary?: boolean; danger?: boolean }[] = [];
  if (booking.status === BookingStatus.Pending) {
    actions.push({ to: `/bookings/${booking.id}/pay`, label: 'Pay now', primary: true });
    actions.push({ to: `/bookings/${booking.id}/edit`, label: 'Edit booking' });
  }
  if (booking.status === BookingStatus.Pending || booking.status === BookingStatus.Confirmed) {
    actions.push({ to: `/bookings/${booking.id}/cancel`, label: 'Cancel booking', danger: true });
  }
  if (booking.status === BookingStatus.Completed) {
    actions.push({ to: `/bookings/${booking.id}/review`, label: 'Write a review', primary: true });
  }
  if (actions.length === 0) return null;
  return (
    <section className="flex flex-col gap-gutter-sm">
      {actions.map((a) => (
        <Link
          key={a.label}
          to={a.to}
          className={`w-full py-3 ${
            a.primary ? primaryButton : a.danger ? `${outlineButton} !text-light-error !border-light-error hover:!bg-light-error-container` : outlineButton
          }`}
        >
          {a.label}
        </Link>
      ))}
    </section>
  );
}

