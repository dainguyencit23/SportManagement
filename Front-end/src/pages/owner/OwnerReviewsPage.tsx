import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { ownerReviewsApi, reviewsApi } from '../../api/endpoints';
import type { PagedResult, RatingSummary, ReviewResponse } from '../../api/types';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { inputClass } from '../../components/OwnerParts';
import Pagination from '../../components/Pagination';
import { Card, EmptyState, ErrorState, Skeleton } from '../../components/States';
import { formatDate, formatRating, parseUtc } from '../../lib/format';
import { useOwnerCenters } from '../../lib/owner';

/** Stitch screen "owner_center_reviews": rating summary and reviews of one center, filter by stars and keyword. */
export default function OwnerReviewsPage() {
  const { centers, error: centersError, reload } = useOwnerCenters();
  const [params, setParams] = useSearchParams();
  const centerId = params.get('center') ?? centers?.[0]?.id ?? '';
  const [rating, setRating] = useState('');
  const [keywordInput, setKeywordInput] = useState('');
  const [keyword, setKeyword] = useState('');
  const [page, setPage] = useState(1);
  const [summary, setSummary] = useState<RatingSummary | null>(null);
  const [data, setData] = useState<PagedResult<ReviewResponse> | null>(null);
  const [error, setError] = useState<string | null>(null);

  // Search after the owner stops typing.
  useEffect(() => {
    const timer = window.setTimeout(() => {
      setKeyword(keywordInput.trim());
      setPage(1);
    }, 350);
    return () => window.clearTimeout(timer);
  }, [keywordInput]);

  useEffect(() => {
    if (!centerId) return;
    const controller = new AbortController();
    setSummary(null);
    reviewsApi
      .summary(centerId, controller.signal)
      .then(setSummary)
      .catch(() => setSummary({ average: null, count: 0 }));
    return () => controller.abort();
  }, [centerId]);

  useEffect(() => {
    if (!centerId) return;
    const controller = new AbortController();
    setData(null);
    setError(null);
    ownerReviewsApi
      .list(
        {
          sportCenterId: centerId,
          rating: rating ? Number(rating) : undefined,
          keyword: keyword || undefined,
          pageNumber: page,
          pageSize: 10,
        },
        controller.signal,
      )
      .then(setData)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [centerId, rating, keyword, page]);

  const filtered = !!(rating || keyword);
  const average = summary?.average ?? null;

  return (
    <OwnerMain>
      <OwnerHeader
        title="Center reviews"
        actions={
          centers &&
          centers.length > 0 && (
            <label className="flex items-center gap-gutter-sm">
              <span className="font-label text-label-md text-light-on-surface">Center</span>
              <select
                value={centerId}
                onChange={(e) => {
                  setParams({ center: e.target.value }, { replace: true });
                  setPage(1);
                }}
                className={`w-72 max-w-full ${inputClass}`}
              >
                {centers.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.centerName}
                  </option>
                ))}
              </select>
            </label>
          )
        }
      />

      {centersError && <ErrorState message={centersError} onRetry={reload} />}
      {centers && centers.length === 0 && (
        <EmptyState icon="reviews" title="No sport centers yet" message="Reviews appear here once players rate your centers." />
      )}

      {centerId && (
        <>
          <Card className="flex flex-wrap items-center justify-between gap-gutter-lg">
            <div className="flex items-center gap-gutter-md">
              <div className="font-display text-display-lg text-light-on-surface tabular-nums">{summary ? formatRating(average) : '–'}</div>
              <div>
                <div
                  className="text-title-lg text-status-amber-text tracking-wider"
                  aria-label={average !== null ? `${average.toFixed(1)} out of 5 stars` : 'No rating yet'}
                >
                  {stars(average)}
                </div>
                <div className="font-body text-body-sm text-light-on-surface-variant tabular-nums">
                  {summary ? `${summary.count} review${summary.count === 1 ? '' : 's'}` : '…'}
                </div>
              </div>
            </div>
            <div className="flex flex-wrap gap-gutter-sm">
              <select
                aria-label="Filter by stars"
                value={rating}
                onChange={(e) => {
                  setRating(e.target.value);
                  setPage(1);
                }}
                className={inputClass}
              >
                <option value="">All stars</option>
                {[5, 4, 3, 2, 1].map((n) => (
                  <option key={n} value={n}>
                    {n} ★
                  </option>
                ))}
              </select>
              <input
                type="search"
                aria-label="Search reviews"
                value={keywordInput}
                onChange={(e) => setKeywordInput(e.target.value)}
                placeholder="Search keyword..."
                className={`w-56 max-w-full ${inputClass}`}
              />
            </div>
          </Card>

          <section className="flex flex-col gap-gutter-md">
            {error && <ErrorState message={error} />}
            {!error && !data && [0, 1, 2].map((i) => <Skeleton key={i} className="h-24" />)}
            {data && data.items.length === 0 && (
              <Card>
                <p className="font-body text-body-md text-light-on-surface-variant">
                  {filtered ? 'No reviews match these filters.' : 'This center has no reviews yet.'}
                </p>
              </Card>
            )}
            {data?.items.map((review) => {
              const created = parseUtc(review.createdAt);
              return (
                <article
                  key={review.id}
                  className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col gap-gutter-sm"
                >
                  <div className="flex items-center justify-between gap-gutter-md">
                    <span className="font-label text-label-lg text-light-on-surface">
                      {review.userName} ·{' '}
                      <span className="font-body text-body-sm text-light-on-surface-variant tabular-nums">{created ? formatDate(created) : ''}</span>
                    </span>
                    <span className="px-2.5 py-0.5 rounded-full bg-status-amber-bg text-status-amber-text font-label text-label-sm tabular-nums">
                      {review.rating} ★
                    </span>
                  </div>
                  {review.comment ? (
                    <p className="font-body text-body-md text-light-on-surface">{review.comment}</p>
                  ) : (
                    <p className="font-body text-body-md text-light-on-surface-variant italic">No comment.</p>
                  )}
                </article>
              );
            })}
            {data && <Pagination page={page} totalPages={data.totalPages} onChange={setPage} />}
          </section>
        </>
      )}
    </OwnerMain>
  );
}

function stars(average: number | null) {
  const full = average === null ? 0 : Math.round(average);
  return '★★★★★'.slice(0, full) + '☆☆☆☆☆'.slice(0, 5 - full);
}
