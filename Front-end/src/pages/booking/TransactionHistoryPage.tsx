import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { paymentsApi } from '../../api/endpoints';
import type { PagedResult, TransactionRow } from '../../api/types';
import ContextHeader from '../../components/ContextHeader';
import Pagination from '../../components/Pagination';
import RequireSignIn from '../../components/RequireSignIn';
import { EmptyState, ErrorState, Skeleton } from '../../components/States';
import { PaymentStatusChip, RefundStatusChip } from '../../components/StatusChips';
import { bookingReference, formatDateTime, formatMoney, parseUtc } from '../../lib/format';

/** Stitch screen "transaction_history": payments (money out) and refunds (money back). */
export default function TransactionHistoryPage() {
  return (
    <div className="min-h-screen flex flex-col max-w-3xl mx-auto bg-light-surface">
      <ContextHeader title="Transaction history" backTo="/bookings" backLabel="Back to My Bookings" />
      <RequireSignIn title="Sign in to see your transactions" message="Your payments and refunds appear here once you sign in.">
        <Transactions />
      </RequireSignIn>
    </div>
  );
}

function Transactions() {
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<PagedResult<TransactionRow> | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setResult(null);
    setError(null);
    paymentsApi
      .history(page, 10, controller.signal)
      .then(setResult)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [page]);

  return (
    <main className="flex-1 px-page-margin pt-gutter-lg pb-12 flex flex-col gap-gutter-md">
      {error && <ErrorState message={error} />}
      {!error && !result && [0, 1, 2].map((i) => <Skeleton key={i} className="h-24" />)}
      {result && result.items.length === 0 && (
        <EmptyState icon="receipt_long" title="No transactions yet" message="Payments and refunds for your bookings appear here." />
      )}
      {result?.items.map((row) => {
        const isRefund = row.rowType === 'Refund';
        const when = parseUtc(row.createdAt);
        return (
          <article
            key={`${row.rowType}-${row.transactionId}`}
            className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex items-center justify-between gap-gutter-md"
          >
            <div className="min-w-0 flex flex-col gap-1">
              <div className="flex items-center gap-gutter-sm">
                <span className="font-label text-label-lg text-light-on-surface">{isRefund ? 'Refund' : 'Payment'}</span>
                {isRefund ? <RefundStatusChip status={row.status} /> : <PaymentStatusChip status={row.status} />}
              </div>
              <div className="font-mono text-mono-md text-light-on-surface-variant truncate">{row.gatewayTransactionNo ?? '—'}</div>
              <div className="font-body text-body-sm text-light-on-surface-variant tabular-nums">
                {when ? formatDateTime(when) : ''} ·{' '}
                <Link to={`/bookings/${row.bookingId}`} className="text-light-primary hover:underline">
                  {bookingReference(row.bookingId)}
                </Link>
              </div>
            </div>
            <div className={`shrink-0 font-headline text-title-lg tabular-nums ${isRefund ? 'text-status-green-text' : 'text-light-on-surface'}`}>
              {isRefund ? '+' : '-'}
              {formatMoney(row.amount)}
            </div>
          </article>
        );
      })}
      {result && <Pagination page={result.pageNumber} totalPages={result.totalPages} onChange={setPage} variant="compact" />}
    </main>
  );
}
