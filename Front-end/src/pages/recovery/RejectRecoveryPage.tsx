import { useState, type FormEvent } from 'react';
import { Link, Navigate, useParams } from 'react-router-dom';
import { recoveriesApi } from '../../api/endpoints';
import { useAuth } from '../../auth/AuthContext';
import { FormAlert, outlineButton, primaryButton } from '../../components/Form';
import Icon from '../../components/Icon';
import RecoveryClosed from '../../components/RecoveryClosed';
import { bookingReference, formatMoney } from '../../lib/format';
import { isOfferClosedError } from '../../lib/recovery';
import { useRecoveryContext } from '../../lib/useRecoveryContext';

const MAX_REASON = 500; // BookingRecoveryService.MaxReasonLength

/** Stitch screen "reject_recovery_options": cancel the booking with a full refund. */
export default function RejectRecoveryPage() {
  const { id = '' } = useParams();
  const { isSignedIn } = useAuth();
  const { notification, booking } = useRecoveryContext(id, isSignedIn);
  const [reason, setReason] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [done, setDone] = useState(false);
  const [closed, setClosed] = useState(false);

  if (!isSignedIn) return <Navigate to={`/sign-in?redirect=${encodeURIComponent(`/recoveries/${id}/reject`)}`} replace />;

  const bookingId = notification?.bookingId ?? booking?.id ?? null;
  if (closed) return <RecoveryClosed bookingId={bookingId} />;

  const ref = bookingId ? ` ${bookingReference(bookingId)}` : '';
  const amount = booking ? formatMoney(booking.totalPrice) : null;

  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const result = await recoveriesApi.reject(id, reason.trim() || undefined);
      if (result.isSuccess) setDone(true);
      else setError(result.message);
    } catch (e) {
      if (isOfferClosedError(e)) setClosed(true);
      else setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  const card = 'w-full max-w-md bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-md p-gutter-xl flex flex-col gap-gutter-lg';

  return (
    <main className="min-h-screen flex flex-col items-center justify-center px-page-margin py-gutter-xl bg-light-surface">
      {!done ? (
        <form onSubmit={submit} className={card}>
          <h1 className="font-headline text-headline-md text-light-on-surface">Reject all options?</h1>
          <div className="flex items-start gap-gutter-sm rounded bg-status-amber-bg text-status-amber-text p-gutter-md">
            <Icon name="warning" className="text-title-lg shrink-0" />
            <p className="font-body text-body-md">
              Your booking{ref} will be cancelled immediately and a 100% refund{amount ? ` (${amount})` : ''} will be issued.
            </p>
          </div>
          <label className="flex flex-col gap-1.5">
            <span className="font-label text-label-md text-light-on-surface">Reason (optional)</span>
            <textarea
              rows={3}
              maxLength={MAX_REASON}
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              placeholder="e.g., Replacement centers are too far for our team..."
              className="w-full rounded border border-light-outline-variant bg-light-surface-container-lowest px-gutter-md py-2.5 font-body text-body-md text-light-on-surface placeholder:text-light-outline focus:border-light-primary focus:ring-1 focus:ring-light-primary"
            />
          </label>
          {error && <FormAlert>{error}</FormAlert>}
          <div className="grid grid-cols-2 gap-gutter-md">
            <Link to={`/recoveries/${id}`} className={`py-3 ${outlineButton}`}>
              Back
            </Link>
            <button
              type="submit"
              disabled={busy}
              className="inline-flex items-center justify-center px-gutter-lg py-3 rounded bg-light-error text-light-on-error font-label text-label-lg hover:opacity-95 disabled:opacity-60"
            >
              {busy ? 'Rejecting…' : 'Confirm reject'}
            </button>
          </div>
        </form>
      ) : (
        <section className={`${card} items-center text-center`}>
          <span className="inline-flex items-center justify-center w-16 h-16 rounded-full bg-status-green-bg text-status-green-text">
            <Icon name="check_circle" filled className="text-display-lg-mobile" />
          </span>
          <h2 className="font-headline text-headline-md text-light-on-surface">Booking cancelled &amp; refunded</h2>
          <p className="font-body text-body-md text-light-on-surface-variant">
            A 100% refund{amount ? ` of ${amount}` : ''} has been initiated for your booking{ref}.
          </p>
          <Link to="/bookings" className={`w-full ${primaryButton}`}>
            View my bookings
          </Link>
        </section>
      )}
    </main>
  );
}
