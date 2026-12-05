import { useEffect, useState, type FormEvent } from 'react';
import { Link, Navigate, useParams } from 'react-router-dom';
import { reviewsApi } from '../../api/endpoints';
import { BookingStatus, type ReviewResponse } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import ContextHeader from '../../components/ContextHeader';
import { FormAlert, outlineButton, primaryButton } from '../../components/Form';
import Icon from '../../components/Icon';
import { ErrorState, Skeleton } from '../../components/States';
import { formatDate } from '../../lib/format';
import { useBookingView } from '../../lib/useBookingView';

const MAX_COMMENT = 255; // ReviewService.MaxCommentLength
const MAX_PAGES = 20;

/** Stitch screen "write_a_review": rate a Completed booking, then edit or delete that review. */
export default function WriteReviewPage() {
  const { id = '' } = useParams();
  const { isSignedIn } = useAuth();
  const { booking, context, error, reload } = useBookingView(id, isSignedIn);
  const [existing, setExisting] = useState<ReviewResponse | null | undefined>(undefined);
  const [editing, setEditing] = useState(false);
  const [rating, setRating] = useState(5);
  const [comment, setComment] = useState('');
  const [busy, setBusy] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // There is no "my review for this booking" API, so search the center's reviews for this booking id.
  useEffect(() => {
    const centerId = context.field?.sportCenterId;
    if (!centerId || !booking) return;
    let cancelled = false;
    (async () => {
      for (let page = 1; page <= MAX_PAGES; page++) {
        const result = await reviewsApi.search({ sportCenterId: centerId, pageNumber: page, pageSize: 50 });
        const match = result.items.find((r) => r.bookingId === booking.id);
        if (match || page >= result.totalPages) {
          if (!cancelled) setExisting(match ?? null);
          return;
        }
      }
      if (!cancelled) setExisting(null);
    })().catch(() => !cancelled && setExisting(null));
    return () => {
      cancelled = true;
    };
  }, [context.field?.sportCenterId, booking]);

  if (!isSignedIn) return <Navigate to={`/sign-in?redirect=${encodeURIComponent(`/bookings/${id}/review`)}`} replace />;

  function startEdit(review: ReviewResponse) {
    setRating(review.rating);
    setComment(review.comment ?? '');
    setEditing(true);
    setNotice(null);
    setFormError(null);
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!booking) return;
    setBusy(true);
    setFormError(null);
    try {
      const saved = existing
        ? await reviewsApi.update(existing.id, rating, comment.trim())
        : await reviewsApi.create(booking.id, rating, comment.trim());
      setExisting(saved);
      setEditing(false);
      setNotice(existing ? 'Your review has been updated.' : 'Thanks! Your review has been posted.');
    } catch (e) {
      setFormError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  async function remove() {
    if (!existing || !window.confirm('Delete your review? This cannot be undone.')) return;
    setBusy(true);
    setFormError(null);
    try {
      await reviewsApi.remove(existing.id);
      setExisting(null);
      setRating(5);
      setComment('');
      setNotice('Your review has been deleted.');
    } catch (e) {
      setFormError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  const showForm = existing === null || editing;

  return (
    <div className="min-h-screen flex flex-col max-w-3xl mx-auto bg-light-surface">
      <ContextHeader title="Write a review" backTo={`/bookings/${id}`} backLabel="Back to booking detail" />
      <main className="flex-1 px-page-margin pt-gutter-lg pb-12 flex flex-col gap-gutter-lg">
        {error && <ErrorState message={error} onRetry={() => reload()} />}
        {!error && (!booking || (booking.status === BookingStatus.Completed && existing === undefined)) && <Skeleton className="h-64" />}

        {booking && booking.status !== BookingStatus.Completed && (
          <FormAlert>
            Only a Completed booking can be reviewed.{' '}
            <Link to={`/bookings/${id}`} className="underline">
              Back to booking
            </Link>
          </FormAlert>
        )}

        {notice && <FormAlert tone="success">{notice}</FormAlert>}

        {booking && booking.status === BookingStatus.Completed && existing !== undefined && (
          <>
            {showForm && (
              <form
                onSubmit={submit}
                className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col gap-gutter-md"
              >
                <div>
                  <h2 className="font-title text-title-md text-light-on-surface">{context.centerName}</h2>
                  <p className="font-body text-body-sm text-light-on-surface-variant">
                    {[context.field?.fieldName, booking.bookingDate ? formatDate(booking.bookingDate) : null].filter(Boolean).join(' · ')}
                  </p>
                </div>
                <div className="flex flex-col gap-1.5">
                  <span className="font-label text-label-md text-light-on-surface">Your rating</span>
                  <div className="flex items-center gap-1" role="radiogroup" aria-label="Star rating">
                    {[1, 2, 3, 4, 5].map((star) => (
                      <button
                        key={star}
                        type="button"
                        role="radio"
                        aria-checked={rating === star}
                        aria-label={star === 1 ? '1 star' : `${star} stars`}
                        onClick={() => setRating(star)}
                        className="p-0.5 rounded hover:bg-light-surface-container-low"
                      >
                        <Icon
                          name="star"
                          filled={star <= rating}
                          className={`text-headline-lg ${star <= rating ? 'text-status-amber-text' : 'text-light-outline-variant'}`}
                        />
                      </button>
                    ))}
                  </div>
                </div>
                <label className="flex flex-col gap-1.5">
                  <span className="font-label text-label-md text-light-on-surface">Comment</span>
                  <textarea
                    rows={3}
                    maxLength={MAX_COMMENT}
                    value={comment}
                    onChange={(e) => setComment(e.target.value)}
                    placeholder="Share your experience with the court and staff..."
                    className="w-full rounded border border-light-outline-variant bg-light-surface-container-lowest px-gutter-md py-2.5 font-body text-body-md text-light-on-surface placeholder:text-light-outline focus:border-light-primary focus:ring-1 focus:ring-light-primary"
                  />
                  <span className="self-end font-body text-body-sm text-light-on-surface-variant tabular-nums">
                    {comment.length}/{MAX_COMMENT}
                  </span>
                </label>
                {formError && <FormAlert>{formError}</FormAlert>}
                <div className="flex items-center justify-end gap-gutter-sm">
                  {editing && (
                    <button type="button" onClick={() => setEditing(false)} disabled={busy} className={outlineButton}>
                      Cancel
                    </button>
                  )}
                  <button type="submit" disabled={busy} className={editing ? primaryButton : `w-full ${primaryButton}`}>
                    {busy ? 'Saving…' : editing ? 'Save review' : 'Submit review'}
                  </button>
                </div>
              </form>
            )}

            {existing && !editing && (
              <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col gap-gutter-sm">
                <div className="flex items-center justify-between">
                  <h2 className="font-title text-title-md text-light-on-surface">My review</h2>
                  <span className="font-label text-label-lg text-status-amber-text tabular-nums">{existing.rating} ★</span>
                </div>
                <p className="font-body text-body-md text-light-on-surface-variant">{existing.comment || 'No comment.'}</p>
                {formError && <FormAlert>{formError}</FormAlert>}
                <div className="flex items-center justify-end gap-gutter-sm">
                  <button type="button" onClick={() => startEdit(existing)} disabled={busy} className={outlineButton}>
                    Edit
                  </button>
                  <button
                    type="button"
                    onClick={remove}
                    disabled={busy}
                    className={`${outlineButton} !text-light-error !border-light-error hover:!bg-light-error-container`}
                  >
                    Delete
                  </button>
                </div>
              </section>
            )}
          </>
        )}
      </main>
    </div>
  );
}
