import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { adminBookingsApi } from '../../api/endpoints';
import type { OwnerBookingRow, PagedResult } from '../../api/types';
import { BookingStatusChip } from '../../components/BookingParts';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { inputClass } from '../../components/OwnerParts';
import Pagination from '../../components/Pagination';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { bookingReference, formatDate, formatMoney } from '../../lib/format';
import { ownerSlotRange } from '../../lib/owner';

const STATUSES = [
  [1, 'Pending'],
  [2, 'Confirmed'],
  [3, 'Recovery required'],
  [4, 'Completed'],
  [5, 'Cancelled'],
  [6, 'Expired'],
  [7, 'No-show'],
] as const;

/** Stitch screen "admin_all_bookings": platform-wide booking ledger with status and date filters. */
export default function AdminBookingsPage() {
  const [params, setParams] = useSearchParams();
  const status = params.get('status') ?? '';
  const date = params.get('date') ?? '';
  const [page, setPage] = useState(1);
  const [data, setData] = useState<PagedResult<OwnerBookingRow> | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  function setFilter(name: string, value: string) {
    const next = new URLSearchParams(params);
    if (value) next.set(name, value);
    else next.delete(name);
    setParams(next, { replace: true });
    setPage(1);
  }

  useEffect(() => {
    const controller = new AbortController();
    setData(null);
    setError(null);
    adminBookingsApi
      .list({ status: status ? Number(status) : undefined, date: date || undefined, pageNumber: page, pageSize: 20 }, controller.signal)
      .then(setData)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [status, date, page, reloadKey]);

  return (
    <OwnerMain>
      <OwnerHeader title="All bookings" subtitle="Platform-wide booking ledger across all sport centers." />
      <Card className="flex flex-col gap-gutter-md">
        <div className="flex flex-wrap gap-gutter-sm">
          <select aria-label="Filter by status" value={status} onChange={(e) => setFilter('status', e.target.value)} className={inputClass}>
            <option value="">All statuses</option>
            {STATUSES.map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
          <input type="date" aria-label="Booking date" value={date} onChange={(e) => setFilter('date', e.target.value)} className={inputClass} />
        </div>
        {error && <ErrorState message={error} onRetry={() => setReloadKey((k) => k + 1)} />}
        {!error && !data && [0, 1, 2, 3].map((i) => <Skeleton key={i} className="h-12" />)}
        {data && data.items.length === 0 && (
          <p className="font-body text-body-md text-light-on-surface-variant py-gutter-md">No bookings match these filters.</p>
        )}
        {data && data.items.length > 0 && (
          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse min-w-[820px] [&_th]:pr-3 [&_td]:pr-3">
              <thead>
                <tr className="border-b border-light-outline-variant font-label text-label-md text-light-on-surface-variant">
                  <th className="py-2.5">Booking ID</th>
                  <th className="py-2.5">Player</th>
                  <th className="py-2.5">Center &amp; field</th>
                  <th className="py-2.5">Date &amp; slots</th>
                  <th className="py-2.5">Total</th>
                  <th className="py-2.5">Status</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-light-outline-variant font-body text-body-md">
                {data.items.map((row) => (
                  <tr key={row.id}>
                    <td className="py-3 font-mono text-label-md tabular-nums whitespace-nowrap">{bookingReference(row.id)}</td>
                    <td className="py-3">
                      <div className="font-label text-label-lg text-light-on-surface whitespace-nowrap">{row.playerName ?? '—'}</div>
                      {row.playerPhone && <div className="font-body text-body-sm text-light-on-surface-variant tabular-nums">{row.playerPhone}</div>}
                    </td>
                    <td className="py-3">
                      {row.sportCenterName ?? '—'} · {row.fieldName ?? '—'}
                    </td>
                    <td className="py-3 tabular-nums whitespace-nowrap">
                      {row.bookingDate ? formatDate(row.bookingDate) : '—'} · {ownerSlotRange(row.bookingSlots) || '—'}
                    </td>
                    <td className="py-3 font-headline text-title-md tabular-nums whitespace-nowrap">{formatMoney(row.totalPrice)}</td>
                    <td className="py-3">
                      <BookingStatusChip status={row.status} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        {data && (
          <div className="flex flex-wrap items-center justify-between gap-gutter-sm">
            <span className="font-body text-body-sm text-light-on-surface-variant tabular-nums">
              {data.totalCount} booking{data.totalCount === 1 ? '' : 's'}
            </span>
            <Pagination page={page} totalPages={data.totalPages} onChange={setPage} />
          </div>
        )}
      </Card>
    </OwnerMain>
  );
}
