import { useEffect, useState, type FormEvent } from 'react';
import { Link, Navigate, useNavigate, useParams } from 'react-router-dom';
import { bookingsApi } from '../../api/endpoints';
import { BookingStatus, type CancellationEligibility } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { FormAlert, outlineButton } from '../../components/Form';
import Icon from '../../components/Icon';
import { ErrorState, Skeleton } from '../../components/States';
import { bookingReference, formatDate, formatMoney } from '../../lib/format';
import { slotRangeText, useBookingView } from '../../lib/useBookingView';

// Mirrors RefundPolicy:PlayerCancellationTiers in the API's appsettings.json; the API has no endpoint for it.
const POLICY = ['48+ hours before start: 100% refund', '24–48 hours before start: 50% refund', 'Under 24 hours: No refund'];

/** Stitch screen "cancel_booking": refund preview, reason, confirm; or "not allowed". */
export default function CancelBookingPage() {
  const { id = '' } = useParams();
  const { isSignedIn } = useAuth();
  const navigate = useNavigate();
  const { booking, context, error, reload } = useBookingView(id, isSignedIn);
  const [eligibility, setEligibility] = useState<CancellationEligibility | null>(null);
  const [eligibilityError, setEligibilityError] = useState<string | null>(null);
  const [reason, setReason] = useState('');
  const [busy, setBusy] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);

  useEffect(() => {
    if (!isSignedIn) return;
    const controller = new AbortController();
    bookingsApi
      .cancellationEligibility(id, controller.signal)
      .then(setEligibility)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setEligibilityError(e.message);
      });
    return () => controller.abort();
  }, [id, isSignedIn]);

  if (!isSignedIn) return <Navigate to={`/sign-in?redirect=${encodeURIComponent(`/bookings/${id}/cancel`)}`} replace />;

  const trimmed = reason.trim();

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!trimmed || trimmed.length > 500) return;
    setBusy(true);
    setSubmitError(null);
    try {
      await bookingsApi.cancel(id, trimmed);
      navigate(`/bookings/${id}`, { replace: true });
    } catch (e) {
      setSubmitError((e as Error).message);
      setBusy(false);
    }
  }

  const loading = (!booking && !error) || (!eligibility && !eligibilityError);
  const summary = booking
    ? [context.field?.fieldName, booking.bookingDate ? formatDate(booking.bookingDate) : null, slotRangeText(booking)].filter(Boolean).join(' · ')
    : '';

  return (
    <main className="min-h-screen flex flex-col items-center justify-center px-page-margin py-gutter-xl bg-light-surface">
      <div className="w-full max-w-md flex flex-col gap-gutter-md">
        {(error || eligibilityError) && <ErrorState message={error ?? eligibilityError ?? ''} onRetry={error ? () => reload() : undefined} />}
        {loading && !error && !eligibilityError && <Skeleton className="h-96" />}

        {booking && eligibility && eligibility.isAllowed && (
          <form
            onSubmit={submit}
            className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-md p-gutter-xl flex flex-col gap-gutter-lg"
          >
            <div className="flex flex-col gap-1">
              <h1 className="font-headline text-headline-md text-light-on-surface">Cancel booking {bookingReference(booking.id)}?</h1>
              <p className="font-body text-body-md text-light-on-surface-variant tabular-nums">{summary}</p>
            </div>

            <div className="rounded bg-light-surface-container-low p-gutter-md flex flex-col gap-1">
              <div className="font-label text-label-md text-light-on-surface">Refund policy</div>
              <ul className="font-body text-body-sm text-light-on-surface-variant">
                {POLICY.map((line) => (
                  <li key={line}>• {line}</li>
                ))}
              </ul>
            </div>

            {booking.status === BookingStatus.Pending ? (
              // An unpaid booking has nothing to refund; the API still reports the tier percentage.
              <div className="rounded border border-light-outline-variant bg-light-surface-container-low px-gutter-md py-3 font-body text-body-md text-light-on-surface-variant">
                This booking has not been paid yet, so there is nothing to refund.
              </div>
            ) : (
              <div className="flex items-center justify-between rounded border border-light-primary bg-light-primary-container px-gutter-md py-3">
                <span className="font-label text-label-lg text-light-on-primary-container">
                  Your refund ({Math.round(eligibility.refundPercentage)}%)
                </span>
                <span className="font-headline text-title-lg text-light-on-primary-container tabular-nums">{formatMoney(eligibility.refundAmount)}</span>
              </div>
            )}
            {eligibility.refundAmount > 0 && (
              <p className="-mt-gutter-sm font-body text-body-sm text-light-on-surface-variant">
                The center owner reviews the refund request before the money is returned to your VNPay account.
              </p>
            )}

            <label className="flex flex-col gap-1.5">
              <span className="font-label text-label-md text-light-on-surface">Cancellation reason (required, 1–500 chars)</span>
              <textarea
                rows={3}
                required
                maxLength={500}
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                placeholder="Tell us why you are cancelling..."
                className="w-full rounded border border-light-outline-variant bg-light-surface-container-lowest px-gutter-md py-2.5 font-body text-body-md text-light-on-surface placeholder:text-light-outline focus:border-light-primary focus:ring-1 focus:ring-light-primary"
              />
              <span className="self-end font-body text-body-sm text-light-on-surface-variant tabular-nums">{reason.length}/500</span>
            </label>

            {submitError && <FormAlert>{submitError}</FormAlert>}

            <div className="grid grid-cols-2 gap-gutter-md">
              <Link to={`/bookings/${id}`} className={`py-3 ${outlineButton}`}>
                Keep booking
              </Link>
              <button
                type="submit"
                disabled={busy || !trimmed}
                className="inline-flex items-center justify-center px-gutter-lg py-3 rounded bg-light-error text-light-on-error font-label text-label-lg hover:opacity-95 disabled:opacity-60 disabled:cursor-not-allowed"
              >
                {busy ? 'Cancelling…' : 'Confirm cancellation'}
              </button>
            </div>
          </form>
        )}

        {eligibility && !eligibility.isAllowed && (
          <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-md p-gutter-xl flex flex-col items-center text-center gap-gutter-md">
            <span className="inline-flex items-center justify-center w-14 h-14 rounded-full bg-light-error-container text-light-error">
              <Icon name="block" className="text-headline-lg" />
            </span>
            <h2 className="font-title text-title-lg text-light-on-surface">Cancellation not allowed</h2>
            <p className="font-body text-body-md text-light-on-surface-variant">
              {eligibility.reason ?? 'This booking cannot be cancelled because the match has already started or was previously checked in.'}
            </p>
            <Link to={`/bookings/${id}`} className={`w-full ${outlineButton}`}>
              Back to booking
            </Link>
          </section>
        )}
      </div>
    </main>
  );
}
