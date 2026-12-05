import { useEffect, useMemo, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { reviewsApi, sportCentersApi } from '../../api/endpoints';
import type { FieldAvailability, FieldResponse, ReviewResponse, SportCenterResponse } from '../../api/types';
import CenterImage from '../../components/CenterImage';
import ContextHeader from '../../components/ContextHeader';
import FavoriteButton from '../../components/FavoriteButton';
import Icon from '../../components/Icon';
import ReviewCard from '../../components/ReviewCard';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { formatMoney, formatRating, formatTime, isPastSlot, todayIso } from '../../lib/format';
import { sportIcon } from '../../lib/sports';
import { useFavorites } from '../../lib/useFavorites';

/** Stitch screen "sport_center_detail". */
export default function SportCenterDetailPage() {
  const { id = '' } = useParams();
  const [center, setCenter] = useState<SportCenterResponse | null>(null);
  const [reviews, setReviews] = useState<ReviewResponse[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const { findByCenter, toggle } = useFavorites();

  useEffect(() => {
    const controller = new AbortController();
    setCenter(null);
    setError(null);
    Promise.all([
      sportCentersApi.get(id, controller.signal),
      reviewsApi.search({ sportCenterId: id, pageSize: 2 }, controller.signal).catch(() => null),
    ])
      .then(([centerData, reviewPage]) => {
        setCenter(centerData);
        setReviews(reviewPage?.items ?? []);
      })
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [id, reloadKey]);

  const fieldGroups = useMemo(() => groupByType(center?.fields ?? []), [center]);

  return (
    <div className="min-h-screen flex flex-col max-w-5xl mx-auto bg-light-surface">
      <ContextHeader
        title={center?.centerName ?? 'Sport center'}
        backTo="/"
        backLabel="Back to centers"
        action={
          center && (
            <FavoriteButton
              isFavorite={Boolean(findByCenter(center.id))}
              onToggle={() => toggle(center.id)}
              className="border border-light-outline-variant shadow-none"
            />
          )
        }
      />

      <main className="flex-1 px-page-margin pt-gutter-lg pb-12 flex flex-col gap-gutter-xl">
        {error && <ErrorState message={error} onRetry={() => setReloadKey((k) => k + 1)} />}
        {!error && !center && (
          <>
            <Skeleton className="aspect-video" />
            <Skeleton className="h-40" />
            <Skeleton className="h-64" />
          </>
        )}

        {center && (
          <>
            <Gallery center={center} />

            <Card className="flex flex-col gap-gutter-md">
              <div className="flex flex-col gap-gutter-xs">
                <div className="flex items-start justify-between gap-gutter-md">
                  <h1 className="font-headline text-headline-lg uppercase tracking-wide text-light-on-surface text-balance">{center.centerName}</h1>
                  <a
                    href="#availability"
                    className="shrink-0 inline-flex items-center gap-1.5 px-gutter-md py-2 rounded bg-light-primary text-light-on-primary font-label text-label-md hover:opacity-95"
                  >
                    View availability
                  </a>
                </div>
                <p className="font-body text-body-md text-light-on-surface-variant flex items-center gap-1.5">
                  <Icon name="location_on" className="text-title-md text-light-outline shrink-0" />
                  <span>{center.fullAddress || center.address}</span>
                </p>
              </div>
              {center.description && <p className="font-body text-body-md text-light-on-surface-variant text-pretty">{center.description}</p>}
              <div className="pt-gutter-sm border-t border-light-surface-container-low flex flex-wrap items-center justify-between gap-gutter-sm">
                <div className="flex items-center gap-gutter-sm">
                  <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full bg-status-amber-bg text-status-amber-text font-label text-label-md tabular-nums">
                    <Icon name="star" filled className="text-body-md" />
                    <span>{formatRating(center.averageRating)}</span>
                  </span>
                  <span className="font-body text-body-md text-light-on-surface-variant tabular-nums">
                    {center.reviewCount} {center.reviewCount === 1 ? 'review' : 'reviews'}
                  </span>
                </div>
                <span className="font-label text-label-md text-light-on-surface-variant tabular-nums">06:00 – 23:00 daily</span>
              </div>
            </Card>

            <section className="flex flex-col gap-gutter-md">
              <h2 className="font-headline text-headline-md text-light-on-surface">Fields &amp; courts</h2>
              {fieldGroups.length === 0 && (
                <p className="font-body text-body-md text-light-on-surface-variant">This center has no fields open for booking yet.</p>
              )}
              {fieldGroups.map(([type, fields]) => (
                <div key={type} className="flex flex-col gap-gutter-sm">
                  <span className="font-label text-label-md text-light-primary uppercase tracking-wide">{type}</span>
                  <div className="grid grid-cols-1 md:grid-cols-2 gap-gutter-md">
                    {fields.map((field) => (
                      <Link
                        key={field.id}
                        to={`/fields/${field.id}`}
                        className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg flex items-center justify-between gap-gutter-md hover:border-light-primary transition-colors"
                      >
                        <div className="flex items-center gap-gutter-md min-w-0">
                          <Icon name={sportIcon(field.fieldType)} className="text-title-lg text-light-primary shrink-0" />
                          <div className="flex flex-col gap-1 min-w-0">
                            <span className="font-title text-title-md text-light-on-surface truncate">{field.fieldName}</span>
                            <span className="font-body text-body-sm text-light-on-surface-variant">{field.fieldType}</span>
                          </div>
                        </div>
                        <div className="text-right shrink-0">
                          <div className="font-title text-title-md text-light-primary tabular-nums">{formatMoney(field.pricePerSlot)}</div>
                          <div className="font-body text-body-sm text-light-on-surface-variant">per hour</div>
                        </div>
                      </Link>
                    ))}
                  </div>
                </div>
              ))}
            </section>

            <AvailabilityMatrix centerId={center.id} />

            <section className="flex flex-col gap-gutter-md">
              <div className="flex items-center justify-between">
                <h2 className="font-headline text-headline-md text-light-on-surface">Reviews</h2>
                <Link to={`/centers/${center.id}/reviews`} className="font-label text-label-lg text-light-primary hover:underline">
                  See all reviews
                </Link>
              </div>
              {reviews.length === 0 ? (
                <p className="font-body text-body-md text-light-on-surface-variant">No reviews yet. Be the first after your game!</p>
              ) : (
                <div className="grid grid-cols-1 md:grid-cols-2 gap-gutter-md">
                  {reviews.map((review) => (
                    <ReviewCard key={review.id} review={review} variant="inline" />
                  ))}
                </div>
              )}
            </section>
          </>
        )}
      </main>
    </div>
  );
}

function groupByType(fields: FieldResponse[]) {
  const groups = new Map<string, FieldResponse[]>();
  fields.forEach((field) => groups.set(field.fieldType, [...(groups.get(field.fieldType) ?? []), field]));
  return [...groups.entries()];
}

function Gallery({ center }: { center: SportCenterResponse }) {
  const images = center.images?.length ? center.images.map((image) => image.imageUrl) : [center.thumbnailUrl ?? null];
  const [index, setIndex] = useState(0);
  const mainType = center.fields?.[0]?.fieldType;

  return (
    <section className="flex flex-col gap-gutter-sm">
      <div className="relative aspect-video rounded-md overflow-hidden bg-light-surface-container-low border border-light-surface-variant">
        <CenterImage src={images[index]} alt={`${center.centerName} photo ${index + 1}`} icon={mainType ? sportIcon(mainType) : 'stadium'} />
        {images.length > 1 && (
          <div className="absolute bottom-3 right-3 px-2.5 py-1 rounded-full bg-light-inverse-surface text-light-inverse-on-surface font-label text-label-sm tabular-nums">
            {index + 1} / {images.length}
          </div>
        )}
      </div>
      {images.length > 1 && (
        <div className="flex items-center justify-center gap-2">
          {images.map((_, i) => (
            <button
              key={i}
              type="button"
              onClick={() => setIndex(i)}
              aria-label={`Photo ${i + 1}`}
              className={`h-2 rounded-full transition-all ${i === index ? 'w-6 bg-light-primary' : 'w-2 bg-light-outline-variant'}`}
            />
          ))}
        </div>
      )}
    </section>
  );
}

function AvailabilityMatrix({ centerId }: { centerId: string }) {
  const [date, setDate] = useState(todayIso);
  const [rows, setRows] = useState<FieldAvailability[] | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!date) return;
    const controller = new AbortController();
    setRows(null);
    setError(null);
    sportCentersApi
      .availability(centerId, date, controller.signal)
      .then(setRows)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [centerId, date]);

  const hours = rows?.[0]?.slots ?? [];

  return (
    <Card className="flex flex-col gap-gutter-md">
      <div id="availability" className="flex flex-col sm:flex-row sm:items-center justify-between gap-gutter-md scroll-mt-20">
        <div>
          <h2 className="font-headline text-headline-md text-light-on-surface">Availability</h2>
          <p className="font-body text-body-sm text-light-on-surface-variant">Tap any green slot to book on that field.</p>
        </div>
        <label className="flex items-center gap-gutter-sm">
          <span className="font-label text-label-md text-light-on-surface">Date *</span>
          <input
            type="date"
            required
            value={date}
            min={todayIso()}
            onChange={(e) => setDate(e.target.value)}
            className="rounded border border-light-outline-variant bg-light-surface-container-lowest px-gutter-md py-1.5 font-body text-body-md text-light-on-surface tabular-nums focus:border-light-primary focus:ring-1 focus:ring-light-primary"
          />
        </label>
      </div>

      <div className="flex items-center gap-gutter-lg">
        <span className="inline-flex items-center gap-1.5 font-label text-label-sm text-light-on-surface-variant">
          <span className="w-3 h-3 rounded-sm bg-light-surface-container-low border border-light-primary" /> Free
        </span>
        <span className="inline-flex items-center gap-1.5 font-label text-label-sm text-light-on-surface-variant">
          <span className="w-3 h-3 rounded-sm border border-light-outline-variant bg-[repeating-linear-gradient(135deg,#EAE7DD,#EAE7DD_3px,#DFDDD5_3px,#DFDDD5_6px)]" /> Booked
        </span>
      </div>

      {error && <ErrorState message={error} />}
      {!error && !rows && <Skeleton className="h-32" />}
      {rows && rows.length === 0 && <p className="font-body text-body-md text-light-on-surface-variant">No fields to show for this date.</p>}

      {rows && rows.length > 0 && (
        <div className="overflow-x-auto pb-1">
          <table className="w-full border-collapse text-left">
            <thead>
              <tr className="border-b border-light-surface-variant">
                <th className="py-2 pr-3 font-label text-label-md text-light-on-surface whitespace-nowrap sticky left-0 bg-light-surface-container-lowest">Field</th>
                {hours.map((slot) => (
                  <th key={slot.slotId} className="px-1.5 py-2 font-label text-label-sm text-light-on-surface-variant text-center tabular-nums">
                    {formatTime(slot.startTime)}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody className="divide-y divide-light-surface-container-low">
              {rows.map((row) => (
                <tr key={row.fieldId}>
                  <td className="py-2.5 pr-3 font-label text-label-md text-light-on-surface whitespace-nowrap sticky left-0 bg-light-surface-container-lowest">
                    {row.fieldName}
                  </td>
                  {row.slots.map((slot) => (
                    <td key={slot.slotId} className="p-1">
                      {slot.isAvailable ? (
                        <Link
                          to={`/fields/${row.fieldId}?date=${date}&slot=${slot.slotId}`}
                          aria-label={`Book ${row.fieldName} at ${formatTime(slot.startTime)}`}
                          className="block px-2 py-1.5 rounded bg-light-surface-container-low border border-light-outline-variant text-light-primary font-label text-label-sm text-center hover:bg-light-primary hover:text-light-on-primary transition-colors"
                        >
                          Free
                        </Link>
                      ) : (
                        <span className="block px-2 py-1.5 rounded border border-light-outline-variant text-light-on-surface-variant font-label text-label-sm text-center bg-[repeating-linear-gradient(135deg,#EAE7DD,#EAE7DD_6px,#DFDDD5_6px,#DFDDD5_12px)]">
                          {isPastSlot(date, slot.startTime) ? 'Past' : 'Full'}
                        </span>
                      )}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </Card>
  );
}
