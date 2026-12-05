import { useEffect, useState } from 'react';
import { useParams } from 'react-router-dom';
import { reviewsApi, sportCentersApi } from '../../api/endpoints';
import type { PagedResult, RatingSummary, ReviewResponse } from '../../api/types';
import ContextHeader from '../../components/ContextHeader';
import Icon from '../../components/Icon';
import Pagination from '../../components/Pagination';
import ReviewCard from '../../components/ReviewCard';
import { Card, EmptyState, ErrorState, Skeleton } from '../../components/States';
import { formatRating } from '../../lib/format';

const STAR_FILTERS = [5, 4, 3, 2, 1];

/** Stitch screen "center_reviews". */
export default function CenterReviewsPage() {
  const { id = '' } = useParams();
  const [centerName, setCenterName] = useState('');
  const [summary, setSummary] = useState<RatingSummary | null>(null);
  const [keyword, setKeyword] = useState('');
  const [debouncedKeyword, setDebouncedKeyword] = useState('');
  const [rating, setRating] = useState<number | undefined>();
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<PagedResult<ReviewResponse> | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    sportCentersApi.get(id, controller.signal).then((c) => setCenterName(c.centerName)).catch(() => undefined);
    reviewsApi.summary(id, controller.signal).then(setSummary).catch(() => undefined);
    return () => controller.abort();
  }, [id]);

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedKeyword(keyword.trim());
      setPage(1);
    }, 300);
    return () => clearTimeout(timer);
  }, [keyword]);

  useEffect(() => {
    const controller = new AbortController();
    setResult(null);
    setError(null);
    reviewsApi
      .search({ sportCenterId: id, rating, keyword: debouncedKeyword, pageNumber: page, pageSize: 10 }, controller.signal)
      .then(setResult)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [id, rating, debouncedKeyword, page]);

  function chooseRating(value?: number) {
    setRating(value);
    setPage(1);
  }

  return (
    <div className="min-h-screen flex flex-col max-w-4xl mx-auto bg-light-surface">
      <ContextHeader
        title="Center reviews"
        backTo={`/centers/${id}`}
        backLabel="Back to sport center"
        subtitle={centerName && <p className="font-body text-body-sm text-light-on-surface-variant truncate">{centerName}</p>}
      />

      <main className="flex-1 px-page-margin pt-gutter-lg pb-12 flex flex-col gap-gutter-lg">
        <Card className="flex items-center gap-gutter-md">
          <div className="font-display text-display-lg-mobile text-light-on-surface tabular-nums">{formatRating(summary?.average)}</div>
          <div>
            <Stars value={summary?.average ?? 0} />
            <div className="font-body text-body-sm text-light-on-surface-variant tabular-nums">
              Based on {summary?.count ?? 0} {summary?.count === 1 ? 'review' : 'reviews'}
            </div>
          </div>
        </Card>

        <section className="flex flex-col gap-gutter-md">
          <label className="flex flex-col gap-1.5 w-full">
            <span className="sr-only">Search reviews</span>
            <div className="relative flex items-center">
              <Icon name="search" className="absolute left-3 text-light-outline text-title-md pointer-events-none" />
              <input
                type="search"
                value={keyword}
                onChange={(e) => setKeyword(e.target.value)}
                placeholder="Search reviews by keyword..."
                className="w-full rounded-md border border-light-outline-variant bg-light-surface-container-lowest pl-10 pr-gutter-md py-2.5 font-body text-body-md text-light-on-surface placeholder:text-light-outline focus:border-light-primary focus:ring-1 focus:ring-light-primary"
              />
            </div>
          </label>
          <div className="flex items-center gap-gutter-sm overflow-x-auto pb-1" role="group" aria-label="Filter by star rating">
            <StarChip active={rating === undefined} onClick={() => chooseRating(undefined)} label="All" />
            {STAR_FILTERS.map((star) => (
              <StarChip key={star} active={rating === star} onClick={() => chooseRating(star)} label={`${star} ★`} />
            ))}
          </div>
        </section>

        {error && <ErrorState message={error} />}
        {!error && !result && [0, 1, 2].map((i) => <Skeleton key={i} className="h-28" />)}
        {result && result.items.length === 0 && (
          rating === undefined && !debouncedKeyword ? (
            <EmptyState icon="rate_review" title="No reviews yet" message="Reviews appear here after players finish their games." />
          ) : (
            <EmptyState icon="rate_review" title="No reviews found" message="Try another star rating or keyword." />
          )
        )}
        {result && result.items.length > 0 && (
          <section className="flex flex-col gap-gutter-md">
            {result.items.map((review) => (
              <ReviewCard key={review.id} review={review} />
            ))}
          </section>
        )}
        {result && <Pagination page={result.pageNumber} totalPages={result.totalPages} onChange={setPage} variant="compact" />}
      </main>
    </div>
  );
}

function Stars({ value }: { value: number }) {
  return (
    <div className="flex items-center gap-0.5 text-status-amber-text" aria-label={`${value.toFixed(1)} out of 5 stars`}>
      {[1, 2, 3, 4, 5].map((i) => {
        const name = value >= i ? 'star' : value >= i - 0.5 ? 'star_half' : 'star';
        const filled = value >= i - 0.5;
        return <Icon key={i} name={name} filled={filled} className={`text-title-md ${filled ? '' : 'text-light-outline-variant'}`} />;
      })}
    </div>
  );
}

function StarChip({ active, onClick, label }: { active: boolean; onClick: () => void; label: string }) {
  return (
    <button
      type="button"
      aria-pressed={active}
      onClick={onClick}
      className={`shrink-0 px-gutter-md py-1.5 rounded-full font-label text-label-md ${
        active
          ? 'bg-light-primary text-light-on-primary'
          : 'bg-light-surface-container-lowest border border-light-outline-variant text-light-on-surface'
      }`}
    >
      {label}
    </button>
  );
}
