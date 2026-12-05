import { useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { ApiError } from '../../api/client';
import { ownerBookingsApi } from '../../api/endpoints';
import { BookingStatus, type OwnerBookingRow } from '../../api/types';
import { BookingStatusChip } from '../../components/BookingParts';
import { FormAlert } from '../../components/Form';
import Icon from '../../components/Icon';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { inputClass } from '../../components/OwnerParts';
import { Card } from '../../components/States';
import { bookingReference, formatDate, todayIso } from '../../lib/format';
import { ownerSlotRange } from '../../lib/owner';

const NOT_FOUND = 'No matching confirmed booking found for this check-in code.';

/** Stitch screen "owner_quick_check_in": type the player's code, see the booking, check in. */
export default function OwnerCheckInPage() {
  const [code, setCode] = useState('');
  const [searching, setSearching] = useState(false);
  const [match, setMatch] = useState<{
    booking: OwnerBookingRow;
    code: string;
  } | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [checking, setChecking] = useState(false);
  const [checkedIn, setCheckedIn] = useState(false);

  async function find(event: FormEvent) {
    event.preventDefault();
    const typed = code.replace(/\s+/g, '').toUpperCase();
    if (!typed) return;
    setSearching(true);
    setError(null);
    setMatch(null);
    setCheckedIn(false);
    try {
      setMatch({ booking: await ownerBookingsApi.byCode(typed), code: typed });
    } catch (e) {
      setError(e instanceof ApiError && e.status === 404 ? NOT_FOUND : (e as Error).message);
    } finally {
      setSearching(false);
    }
  }

  async function checkIn() {
    if (!match) return;
    setChecking(true);
    setError(null);
    try {
      await ownerBookingsApi.checkIn(match.booking.id, match.code);
      setCheckedIn(true);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setChecking(false);
    }
  }

  const booking = match?.booking;
  const isToday = booking?.bookingDate === todayIso();

  return (
    <OwnerMain narrow>
      <OwnerHeader title="Quick check-in" subtitle="Enter the player's check-in code to verify and check in." backTo="/owner/bookings" />

      <Card className="flex flex-col gap-gutter-md p-gutter-xl">
        <form onSubmit={find} className="flex flex-col sm:flex-row gap-gutter-sm">
          <input
            type="text"
            aria-label="Check-in code"
            value={code}
            autoFocus
            autoComplete="off"
            maxLength={20}
            onChange={(e) => setCode(e.target.value)}
            placeholder="e.g., K4VWJFQE"
            className={`flex-1 ${inputClass} py-3 font-mono text-title-lg tracking-widest uppercase`}
          />
          <button
            type="submit"
            disabled={searching || !code.trim()}
            className="px-gutter-xl py-3 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:opacity-95 disabled:opacity-60"
          >
            {searching ? 'Searching…' : 'Find booking'}
          </button>
        </form>

        {error && (
          <div
            role="alert"
            className="flex items-center gap-gutter-sm rounded bg-light-error-container text-light-on-error-container px-gutter-md py-3 font-body text-body-md"
          >
            <Icon name="error" className="text-title-md shrink-0" />
            <span>{error}</span>
          </div>
        )}

        {booking && (
          <div
            className={`rounded-md border-2 p-gutter-lg flex flex-col gap-gutter-md ${booking.status === BookingStatus.Confirmed ? 'border-light-primary bg-light-primary-container/40' : 'border-light-outline-variant'}`}
          >
            <div className="flex flex-wrap items-start justify-between gap-gutter-md">
              <div>
                <div className="font-title text-title-lg text-light-on-surface">
                  {booking.playerName ?? 'Player'} · {bookingReference(booking.id)}
                </div>
                <div className="font-body text-body-md text-light-on-surface-variant tabular-nums">
                  {booking.fieldName} — {booking.fieldType} · {booking.bookingDate ? formatDate(booking.bookingDate) : '—'} ·{' '}
                  {ownerSlotRange(booking.bookingSlots)}
                </div>
                <div className="font-body text-body-sm text-light-on-surface-variant">{booking.sportCenterName}</div>
              </div>
              <BookingStatusChip status={booking.status} />
            </div>

            {booking.status === BookingStatus.Confirmed && !checkedIn && (
              <>
                {!isToday && (
                  <FormAlert>
                    This booking is for {booking.bookingDate ? formatDate(booking.bookingDate) : 'another day'}, not today. Check the date with the player.
                  </FormAlert>
                )}
                <button
                  type="button"
                  disabled={checking}
                  onClick={checkIn}
                  className="self-start px-gutter-xl py-3 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:opacity-95 disabled:opacity-60"
                >
                  {checking ? 'Checking in…' : 'Check in'}
                </button>
              </>
            )}
            {checkedIn && <FormAlert tone="success">Checked in. The player can go to {booking.fieldName}.</FormAlert>}
            {booking.status !== BookingStatus.Confirmed && (
              <p className="font-body text-body-md text-light-on-surface-variant">
                Only confirmed bookings can be checked in. This booking cannot be used now.
              </p>
            )}
            <Link to={`/owner/bookings?booking=${booking.id}`} className="self-start font-label text-label-md text-light-primary hover:underline">
              Open in booking management
            </Link>
          </div>
        )}
      </Card>
    </OwnerMain>
  );
}
