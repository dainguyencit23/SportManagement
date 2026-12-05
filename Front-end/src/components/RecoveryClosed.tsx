import { Link } from 'react-router-dom';
import { bookingReference } from '../lib/format';
import { primaryButton } from './Form';
import Icon from './Icon';

/** Stitch screen "recovery_offer_closed". */
export default function RecoveryClosed({ bookingId }: { bookingId?: string | null }) {
  return (
    <main className="min-h-screen flex flex-col items-center justify-center px-page-margin py-gutter-xl bg-light-surface">
      <section className="w-full max-w-md bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-xl flex flex-col items-center text-center gap-gutter-lg">
        <span className="inline-flex items-center justify-center w-16 h-16 rounded-full bg-status-gray-bg text-status-gray-text">
          <Icon name="event_busy" className="text-display-lg-mobile" />
        </span>
        <div className="flex flex-col gap-gutter-sm">
          <h1 className="font-headline text-headline-md text-light-on-surface text-balance">This offer has expired or is no longer available</h1>
          <p className="font-body text-body-md text-light-on-surface-variant">
            The selection deadline has passed or {bookingId ? `booking ${bookingReference(bookingId)}` : 'the booking'} has already been
            cancelled or moved.
          </p>
        </div>
        <Link to={bookingId ? `/bookings/${bookingId}` : '/bookings'} className={`w-full ${primaryButton}`}>
          {bookingId ? `View booking ${bookingReference(bookingId)}` : 'View my bookings'}
        </Link>
      </section>
    </main>
  );
}
