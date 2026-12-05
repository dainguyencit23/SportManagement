import { useEffect, useState } from 'react';
import { adminCentersApi, adminReviewsApi, reviewsApi } from '../../api/endpoints';
import type { PagedResult, ReviewResponse, SportCenterResponse } from '../../api/types';
import Avatar from '../../components/Avatar';
import { FormAlert } from '../../components/Form';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { inputClass, smallButton, smallDangerButton } from '../../components/OwnerParts';
import Pagination from '../../components/Pagination';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { formatDate, parseUtc } from '../../lib/format';

/** Stitch screen "admin_review_moderation": search reviews across centers and delete ones that break the rules. */
export default function AdminReviewsPage() {
  const [centers, setCenters] = useState<SportCenterResponse[]>([]);
  const [centerId, setCenterId] = useState('');
  const [rating, setRating] = useState('');
  const [keywordInput, setKeywordInput] = useState('');
  const [keyword, setKeyword] = useState('');
  const [page, setPage] = useState(1);
  const [data, setData] = useState<PagedResult<ReviewResponse> | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [confirmId, setConfirmId] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<{ tone: 'success' | 'error'; text: string } | null>(null);

  useEffect(() => {
    adminCentersApi
      .search({ pageSize: 100 })
      .then((p) => setCenters(p.items))
      .catch(() => setCenters([]));
  }, []);

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setKeyword(keywordInput.trim());
      setPage(1);
    }, 350);
    return () => window.clearTimeout(timer);
  }, [keywordInput]);

  useEffect(() => {
    const controller = new AbortController();
    setData(null);
    setError(null);
    reviewsApi
      .search(
        { sportCenterId: centerId || undefined, rating: rating ? Number(rating) : undefined, keyword: keyword || undefined, pageNumber: page, pageSize: 10 },
        controller.signal,
      )
      .then(setData)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [centerId, rating, keyword, page, reloadKey]);

  const centerName = (id: string) => centers.find((c) => c.id === id)?.centerName ?? '';

  async function remove(review: ReviewResponse) {
    setBusy(true);
    setNotice(null);
    try {
      await adminReviewsApi.remove(review.id);
      setNotice({ tone: 'success', text: `${review.userName}'s review was deleted and the center's rating recalculated.` });
      setConfirmId(null);
      setReloadKey((k) => k + 1);
    } catch (e) {
      setNotice({ tone: 'error', text: (e as Error).message });
    } finally {
      setBusy(false);
    }
  }

  return (
    <OwnerMain>
      <OwnerHeader
        title="Review moderation"
        subtitle="Search player reviews by sport center, star rating, and keyword, and remove reviews that break platform rules."
      />
      {notice && <FormAlert tone={notice.tone}>{notice.text}</FormAlert>}

      <Card className="flex flex-wrap gap-gutter-sm">
        <select
          aria-label="Filter by sport center"
          value={centerId}
          onChange={(e) => {
            setCenterId(e.target.value);
            setPage(1);
          }}
          className={inputClass}
        >
          <option value="">All sport centers</option>
          {centers.map((c) => (
            <option key={c.id} value={c.id}>
              {c.centerName}
            </option>
          ))}
        </select>
        <select
          aria-label="Filter by rating"
          value={rating}
          onChange={(e) => {
            setRating(e.target.value);
            setPage(1);
          }}
          className={inputClass}
        >
          <option value="">All ratings</option>
          {[1, 2, 3, 4, 5].map((n) => (
            <option key={n} value={n}>
              {n} star{n === 1 ? '' : 's'}
            </option>
          ))}
        </select>
        <input
          type="search"
          aria-label="Search reviews"
          value={keywordInput}
          onChange={(e) => setKeywordInput(e.target.value)}
          placeholder="Search keyword..."
          className={`flex-1 min-w-[200px] ${inputClass}`}
        />
      </Card>

      <section className="flex flex-col gap-gutter-md">
        {error && <ErrorState message={error} onRetry={() => setReloadKey((k) => k + 1)} />}
        {!error && !data && [0, 1, 2].map((i) => <Skeleton key={i} className="h-24" />)}
        {data && data.items.length === 0 && (
          <Card>
            <p className="font-body text-body-md text-light-on-surface-variant">No reviews match these filters.</p>
          </Card>
        )}
        {data?.items.map((review) => {
          const created = parseUtc(review.createdAt);
          return (
            <Card key={review.id} className="flex flex-col gap-gutter-sm">
              <div className="flex flex-wrap items-start justify-between gap-gutter-md">
                <div className="flex items-center gap-gutter-sm min-w-0">
                  <Avatar name={review.userName} url={review.userAvatarUrl} className="w-9 h-9 text-label-md" />
                  <div className="min-w-0">
                    <div className="font-label text-label-lg text-light-on-surface">
                      {review.userName}
                      {centerName(review.sportCenterId) && <span className="text-light-on-surface-variant"> · {centerName(review.sportCenterId)}</span>}
                    </div>
                    <div className="font-body text-body-sm text-light-on-surface-variant tabular-nums">
                      ★ {review.rating.toFixed(1)} · {created ? formatDate(created) : ''}
                    </div>
                  </div>
                </div>
                {confirmId !== review.id && (
                  <button type="button" onClick={() => setConfirmId(review.id)} className={smallDangerButton}>
                    Delete review
                  </button>
                )}
              </div>
              <p className={`font-body text-body-md ${review.comment ? 'text-light-on-surface' : 'text-light-on-surface-variant italic'}`}>
                {review.comment || 'No comment.'}
              </p>
              {confirmId === review.id && (
                <div className="rounded bg-light-error-container p-gutter-md flex flex-col gap-gutter-sm">
                  <p className="font-label text-label-lg text-light-on-error-container">Delete review?</p>
                  <p className="font-body text-body-md text-light-on-error-container">
                    Removing this review deletes it from {centerName(review.sportCenterId) || 'the center'} and recalculates the center&apos;s average rating.
                  </p>
                  <div className="flex gap-2">
                    <button type="button" onClick={() => setConfirmId(null)} className={smallButton}>
                      Keep review
                    </button>
                    <button type="button" disabled={busy} onClick={() => remove(review)} className={`${smallDangerButton} bg-light-surface-container-lowest`}>
                      {busy ? 'Deleting…' : 'Confirm delete'}
                    </button>
                  </div>
                </div>
              )}
            </Card>
          );
        })}
        {data && <Pagination page={page} totalPages={data.totalPages} onChange={setPage} />}
      </section>
    </OwnerMain>
  );
}
