import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { bookingsApi } from '../../api/endpoints';
import { BookingStatus, type BookingDetail, type BookingResponse } from '../../api/types';
import { BookingStatusChip } from '../../components/BookingParts';
import Pagination from '../../components/Pagination';
import RequireSignIn from '../../components/RequireSignIn';
import { EmptyState, ErrorState, Skeleton } from '../../components/States';
import { fieldLabel, loadFieldContext, type FieldContext } from '../../lib/bookingContext';
import { formatDate, formatMoney } from '../../lib/format';
import { slotRangeText } from '../../lib/useBookingView';

const TABS = [
  { key: 'upcoming', label: 'Upcoming', statuses: [BookingStatus.Confirmed, BookingStatus.RecoveryRequired] },
  { key: 'pending', label: 'Pending', statuses: [BookingStatus.Pending] },
  { key: 'completed', label: 'Completed', statuses: [BookingStatus.Completed, BookingStatus.NoShow] },
  { key: 'cancelled', label: 'Cancelled', statuses: [BookingStatus.Cancelled, BookingStatus.Expired] },
] as const;

type TabKey = (typeof TABS)[number]['key'];
const PAGE_SIZE = 10;
// ASSUMPTION: A player has at most a few hundred bookings, so all pages of /api/bookings/mine are loaded
// and filtered by tab here (the API has no status filter). 10 pages × 50 is the safety cap.
const MAX_API_PAGES = 10;

interface CardData {
  detail: BookingDetail;
  context: FieldContext;
}

/** Stitch screen "my_bookings". */
export default function MyBookingsPage() {
  return (
    <RequireSignIn title="Sign in to see your bookings" message="Your upcoming, pending and past bookings appear here once you sign in.">
      <MyBookings />
    </RequireSignIn>
  );
}

function MyBookings() {
  const [bookings, setBookings] = useState<BookingResponse[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [tab, setTab] = useState<TabKey>('upcoming');
  const [page, setPage] = useState(1);
  const [cards, setCards] = useState<Record<string, CardData>>({});

  async function load(signal?: AbortSignal) {
    setError(null);
    try {
      const all: BookingResponse[] = [];
      for (let p = 1; p <= MAX_API_PAGES; p++) {
        const result = await bookingsApi.mine(p, 50, signal);
        all.push(...result.items);
        if (p >= result.totalPages) break;
      }
      setBookings(all);
    } catch (e) {
      if ((e as Error).name !== 'AbortError') setError((e as Error).message);
    }
  }

  useEffect(() => {
    const controller = new AbortController();
    load(controller.signal);
    return () => controller.abort();
  }, []);

  const filtered = useMemo(() => {
    const statuses: readonly number[] = TABS.find((t) => t.key === tab)!.statuses;
    const list = (bookings ?? []).filter((b) => statuses.includes(b.status));
    // Upcoming and Pending read best soonest first; history newest first (the API order).
    if (tab === 'upcoming' || tab === 'pending') {
      return [...list].sort((a, b) => (a.bookingDate ?? '').localeCompare(b.bookingDate ?? ''));
    }
    return list;
  }, [bookings, tab]);

  const totalPages = Math.max(1, Math.ceil(filtered.length / PAGE_SIZE));
  const visible = filtered.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE);

  // The list DTO has no slots or names, so load the detail of the bookings on screen.
  useEffect(() => {
    const missing = visible.filter((b) => !cards[b.id]);
    if (missing.length === 0) return;
    let cancelled = false;
    Promise.all(
      missing.map(async (b) => {
        const detail = await bookingsApi.get(b.id);
        return [b.id, { detail, context: await loadFieldContext(detail.fieldId) }] as const;
      }),
    )
      .then((entries) => {
        if (!cancelled) setCards((current) => ({ ...current, ...Object.fromEntries(entries) }));
      })
      .catch(() => undefined);
    return () => {
      cancelled = true;
    };
    // `visible` is derived from these values.
  }, [filtered, page]); // eslint-disable-line react-hooks/exhaustive-deps

  function chooseTab(key: TabKey) {
    setTab(key);
    setPage(1);
  }

  return (
    <main className="flex-1 px-page-margin pt-gutter-lg pb-24 flex flex-col gap-gutter-lg">
      <div className="flex items-center justify-between gap-gutter-md flex-wrap">
        <h1 className="font-headline text-headline-lg text-light-on-surface">My bookings</h1>
        <div className="flex items-center gap-gutter-sm font-label text-label-md">
          <Link to="/refunds" className="text-light-primary hover:underline">
            Refunds
          </Link>
          <span className="text-light-outline">·</span>
          <Link to="/transactions" className="text-light-primary hover:underline">
            Transactions
          </Link>
        </div>
      </div>

      <div className="flex items-center gap-gutter-sm overflow-x-auto pb-1" role="tablist" aria-label="Booking status tabs">
        {TABS.map((t) => (
          <button
            key={t.key}
            type="button"
            role="tab"
            aria-selected={tab === t.key}
            onClick={() => chooseTab(t.key)}
            className={`shrink-0 px-gutter-md py-1.5 rounded-full font-label text-label-md ${
              tab === t.key
                ? 'bg-light-primary text-light-on-primary'
                : 'bg-light-surface-container-lowest border border-light-outline-variant text-light-on-surface'
            }`}
          >
            {t.label}
          </button>
        ))}
      </div>

      {error && <ErrorState message={error} onRetry={() => load()} />}
      {!error && !bookings && [0, 1, 2].map((i) => <Skeleton key={i} className="h-28" />)}

      {bookings && filtered.length === 0 && (
        <EmptyState
          icon="calendar_month"
          title={tab === 'upcoming' ? 'No upcoming bookings' : `No ${tab} bookings`}
          message={tab === 'upcoming' || tab === 'pending' ? 'Find a center and book a field to see it here.' : 'Bookings move here as they finish.'}
          action={tab === 'upcoming' || tab === 'pending' ? { label: 'Find a center', to: '/' } : undefined}
        />
      )}

      {visible.length > 0 && (
        <section className="flex flex-col gap-gutter-md" role="tabpanel">
          {visible.map((booking) => {
            const card = cards[booking.id];
            const time = card ? slotRangeText(card.detail) : '';
            return (
              <Link
                key={booking.id}
                to={`/bookings/${booking.id}`}
                className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex flex-col gap-gutter-sm hover:bg-light-surface-container-low transition-colors"
              >
                <div className="flex items-start justify-between gap-gutter-md">
                  <div className="min-w-0">
                    <h2 className="font-title text-title-md text-light-on-surface">{card ? fieldLabel(card.context.field) : 'Loading…'}</h2>
                    <p className="font-body text-body-sm text-light-on-surface-variant truncate">{card?.context.centerName ?? ''}</p>
                  </div>
                  <BookingStatusChip status={booking.status} />
                </div>
                <div className="flex items-center justify-between gap-gutter-md">
                  <span className="font-body text-body-md text-light-on-surface-variant tabular-nums">
                    {booking.bookingDate ? formatDate(booking.bookingDate) : '—'}
                    {time ? ` · ${time}` : ''}
                  </span>
                  <span className="font-label text-label-lg text-light-on-surface tabular-nums">{formatMoney(booking.totalPrice)}</span>
                </div>
              </Link>
            );
          })}
        </section>
      )}

      {bookings && <Pagination page={page} totalPages={totalPages} onChange={setPage} variant="compact" />}
    </main>
  );
}
