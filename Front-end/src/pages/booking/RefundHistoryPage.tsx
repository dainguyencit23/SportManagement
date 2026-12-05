import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { refundsApi } from '../../api/endpoints';
import type { PagedResult, RefundDetail } from '../../api/types';
import ContextHeader from '../../components/ContextHeader';
import Pagination from '../../components/Pagination';
import RequireSignIn from '../../components/RequireSignIn';
import { EmptyState, ErrorState, Skeleton } from '../../components/States';
import { RefundStatusChip } from '../../components/StatusChips';
import { bookingReference, formatDate, formatMoney, parseUtc } from '../../lib/format';

/** Stitch screen "refund_history". */
export default function RefundHistoryPage() {
  return (
    <div className="min-h-screen flex flex-col max-w-3xl mx-auto bg-light-surface">
      <ContextHeader title="Refund history" backTo="/bookings" backLabel="Back to My Bookings" />
      <RequireSignIn title="Sign in to see your refunds" message="Refunds for cancelled bookings appear here once you sign in.">
        <Refunds />
      </RequireSignIn>
    </div>
  );
}

function Refunds() {
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<PagedResult<RefundDetail> | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setResult(null);
    setError(null);
    refundsApi
      .mine(page, 10, controller.signal)
      .then(setResult)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [page]);

  return (
    <main className="flex-1 px-page-margin pt-gutter-lg pb-12 flex flex-col gap-gutter-md">
      {error && <ErrorState message={error} />}
      {!error && !result && [0, 1, 2].map((i) => <Skeleton key={i} className="h-32" />)}
      {result && result.items.length === 0 && (
        <EmptyState icon="currency_exchange" title="No refunds yet" message="When you cancel a paid booking, its refund appears here." />
      )}
      {result?.items.map((refund) => {
        const refunded = parseUtc(refund.refundedAt);
        return (
          <article
            key={refund.refundId}
            className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col gap-gutter-sm"
          >
            <div className="flex items-start justify-between gap-gutter-md">
              <div>
                <Link to={`/bookings/${refund.bookingId}`} className="font-label text-label-md text-light-primary hover:underline">
                  Booking {bookingReference(refund.bookingId)}
                </Link>
                <div className="font-headline text-title-lg text-light-on-surface tabular-nums">{formatMoney(refund.amount)}</div>
              </div>
              <RefundStatusChip status={refund.status} />
            </div>
            {refund.reason && <p className="font-body text-body-sm text-light-on-surface-variant">Reason: {refund.reason}</p>}
            {refund.rejectReason && (
              <p className="rounded bg-light-error-container px-gutter-md py-2 font-body text-body-sm text-light-on-error-container">
                Rejection reason: {refund.rejectReason}
              </p>
            )}
            <div className="flex items-center justify-between font-body text-body-sm text-light-on-surface-variant tabular-nums">
              <span>Requested: {formatDate(parseUtc(refund.createdAt) ?? refund.createdAt)}</span>
              <span>Refunded: {refunded ? formatDate(refunded) : '—'}</span>
            </div>
          </article>
        );
      })}
      {result && <Pagination page={result.pageNumber} totalPages={result.totalPages} onChange={setPage} variant="compact" />}
    </main>
  );
}
