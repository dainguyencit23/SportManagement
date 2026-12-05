import type { ReviewResponse } from '../api/types';
import { formatDate, initials } from '../lib/format';

export default function ReviewCard({ review, variant = 'chip' }: { review: ReviewResponse; variant?: 'chip' | 'inline' }) {
  return (
    <article className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col gap-gutter-sm">
      <div className="flex items-center justify-between gap-gutter-sm">
        <div className="flex items-center gap-gutter-sm min-w-0">
          {review.userAvatarUrl ? (
            <img src={review.userAvatarUrl} alt={review.userName} className="w-9 h-9 rounded-full object-cover" />
          ) : (
            <div className="w-9 h-9 rounded-full bg-light-primary-container text-light-on-primary-container flex items-center justify-center font-label text-label-md shrink-0">
              {initials(review.userName)}
            </div>
          )}
          <div className="min-w-0">
            <div className="font-label text-label-lg text-light-on-surface truncate">{review.userName}</div>
            <div className="font-body text-body-sm text-light-on-surface-variant tabular-nums">{formatDate(review.createdAt)}</div>
          </div>
        </div>
        {variant === 'chip' ? (
          <span className="px-2.5 py-0.5 rounded-full bg-status-amber-bg text-status-amber-text font-label text-label-md tabular-nums shrink-0">
            {review.rating} ★
          </span>
        ) : (
          <span className="inline-flex items-center gap-0.5 text-status-amber-text font-label text-label-md tabular-nums shrink-0">
            <span className="material-symbols-outlined icon-filled text-body-md" aria-hidden="true">star</span>
            {review.rating.toFixed(1)}
          </span>
        )}
      </div>
      {review.comment && <p className="font-body text-body-md text-light-on-surface-variant text-pretty">{review.comment}</p>}
    </article>
  );
}
