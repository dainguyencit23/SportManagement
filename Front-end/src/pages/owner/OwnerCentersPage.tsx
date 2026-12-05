import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ownerFieldsApi } from '../../api/endpoints';
import CenterImage from '../../components/CenterImage';
import Icon from '../../components/Icon';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { StatusPill } from '../../components/OwnerParts';
import { EmptyState, ErrorState, Skeleton } from '../../components/States';
import { formatRating } from '../../lib/format';
import { useOwnerCenters } from '../../lib/owner';

/** Stitch screen "owner_my_centers": card grid of the owner's sport centers. */
export default function OwnerCentersPage() {
  const { centers, error, reload } = useOwnerCenters();
  const [fieldCounts, setFieldCounts] = useState<Record<string, number>>({});

  // "/sport-centers/mine" does not include fields, so count them per center.
  useEffect(() => {
    if (!centers) return;
    const controller = new AbortController();
    centers.forEach((c) =>
      ownerFieldsApi
        .mine(c.id, controller.signal)
        .then((fields) =>
          setFieldCounts((current) => ({
            ...current,
            [c.id]: fields.filter((f) => f.status !== 'Inactive').length,
          })),
        )
        .catch(() => undefined),
    );
    return () => controller.abort();
  }, [centers]);

  return (
    <OwnerMain>
      <OwnerHeader
        title="My sport centers"
        subtitle="Manage your sports complexes, facilities, and fields."
        actions={
          <Link
            to="/owner/centers/new"
            className="inline-flex items-center gap-gutter-sm px-gutter-lg py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:opacity-95"
          >
            <Icon name="add" className="text-title-md" />
            Create center
          </Link>
        }
      />

      {error && <ErrorState message={error} onRetry={reload} />}
      {!error && !centers && (
        <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-gutter-lg">
          {[0, 1, 2].map((i) => (
            <Skeleton key={i} className="h-72" />
          ))}
        </div>
      )}
      {centers && centers.length === 0 && (
        <EmptyState
          icon="stadium"
          title="No sport centers yet"
          message="Create your first center, then add its fields and pricing."
          action={{ label: 'Create center', to: '/owner/centers/new' }}
        />
      )}
      {centers && centers.length > 0 && (
        <section className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-gutter-lg items-stretch">
          {centers.map((center) => (
            <article
              key={center.id}
              className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm overflow-hidden flex flex-col h-full"
            >
              <div className="h-40 shrink-0">
                <CenterImage src={center.thumbnailUrl} alt={center.centerName} />
              </div>
              <div className="p-gutter-lg flex-1 flex flex-col justify-between gap-gutter-md">
                <div className="flex flex-col gap-1">
                  <div className="flex items-start justify-between gap-2">
                    <h2 className="font-title text-title-md text-light-on-surface">{center.centerName}</h2>
                    <StatusPill status={center.status} />
                  </div>
                  <p className="font-body text-body-sm text-light-on-surface-variant">{center.fullAddress || center.address}</p>
                </div>
                <div className="pt-gutter-sm border-t border-light-surface-container-low flex items-center justify-between">
                  <span className="font-label text-label-md text-light-on-surface tabular-nums">
                    {fieldCounts[center.id] ?? '…'} fields · {center.reviewCount > 0 ? `${formatRating(center.averageRating)} ★` : 'No reviews'}
                  </span>
                  <Link to={`/owner/centers/${center.id}`} className="font-label text-label-md text-light-primary hover:underline">
                    Manage
                  </Link>
                </div>
              </div>
            </article>
          ))}
        </section>
      )}
    </OwnerMain>
  );
}
