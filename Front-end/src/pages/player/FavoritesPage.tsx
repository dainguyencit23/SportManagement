import { useState } from 'react';
import { Link } from 'react-router-dom';
import type { FavoriteResponse } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import CenterImage from '../../components/CenterImage';
import Icon from '../../components/Icon';
import { EmptyState, ErrorState, Skeleton } from '../../components/States';
import { formatMoney, formatRating } from '../../lib/format';
import { useFavorites } from '../../lib/useFavorites';

/** Stitch screen "favorites". */
export default function FavoritesPage() {
  const { isSignedIn } = useAuth();
  const { favorites, loading, error, reload, remove } = useFavorites();

  if (!isSignedIn) {
    return (
      <main className="flex-1 px-page-margin pt-gutter-lg pb-24 flex flex-col gap-gutter-lg">
        <h1 className="font-headline text-headline-lg text-light-on-surface">Favorites</h1>
        <EmptyState
          icon="lock"
          title="Sign in to see your favorites"
          message="Your saved sports centers are kept in your account."
          action={{ label: 'Sign in', to: '/sign-in?redirect=/favorites' }}
        />
      </main>
    );
  }

  return (
    <main className="flex-1 px-page-margin pt-gutter-lg pb-24 flex flex-col gap-gutter-lg">
      <div>
        <h1 className="font-headline text-headline-lg text-light-on-surface">Favorites</h1>
        <p className="font-body text-body-md text-light-on-surface-variant tabular-nums">
          {favorites.length === 1 ? '1 saved sports center' : `${favorites.length} saved sports centers`}
        </p>
      </div>

      {error && <ErrorState message={error} onRetry={() => void reload()} />}
      {loading && favorites.length === 0 && (
        <section className="grid grid-cols-1 md:grid-cols-2 gap-gutter-lg">
          <Skeleton className="h-72" />
          <Skeleton className="h-72" />
        </section>
      )}

      {!loading && !error && favorites.length === 0 && (
        <EmptyState
          icon="favorite_border"
          title="No favorite centers yet"
          message="Tap the heart icon on any sports center to save it here for quick rebooking."
          action={{ label: 'Browse sports centers', to: '/' }}
        />
      )}

      {favorites.length > 0 && (
        <section className="grid grid-cols-1 md:grid-cols-2 gap-gutter-lg items-stretch">
          {favorites.map((favorite) => (
            <FavoriteCard key={favorite.id} favorite={favorite} onRemove={() => remove(favorite.id)} />
          ))}
        </section>
      )}
    </main>
  );
}

function FavoriteCard({ favorite, onRemove }: { favorite: FavoriteResponse; onRemove: () => Promise<void> }) {
  const center = favorite.sportCenter;
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleRemove() {
    setBusy(true);
    setError(null);
    try {
      await onRemove();
    } catch (e) {
      setError((e as Error).message);
      setBusy(false);
    }
  }

  return (
    <article className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm overflow-hidden flex flex-col h-full">
      <div className="relative aspect-video bg-light-surface-container-low overflow-hidden">
        <CenterImage src={center.imageUrl} alt={center.centerName} />
      </div>
      <div className="p-gutter-lg flex-1 flex flex-col justify-between gap-gutter-md">
        <div className="flex flex-col gap-gutter-xs">
          <div className="flex items-start justify-between gap-gutter-sm">
            <Link to={`/centers/${center.id}`} className="font-title text-title-md text-light-on-surface hover:text-light-primary">
              {center.centerName}
            </Link>
            <span className="inline-flex items-center gap-1 shrink-0 font-label text-label-md text-light-on-surface tabular-nums">
              <Icon name="star" filled className="text-body-md text-status-amber-text" /> {formatRating(center.averageRating)}
            </span>
          </div>
          <p className="font-body text-body-sm text-light-on-surface-variant">{center.fullAddress || center.address}</p>
          {center.minPricePerSlot != null && (
            <div className="font-label text-label-md text-light-primary tabular-nums">From {formatMoney(center.minPricePerSlot)} / slot</div>
          )}
          {error && <p className="font-body text-body-sm text-light-error">{error}</p>}
        </div>
        <div className="pt-gutter-sm border-t border-light-surface-container-low flex items-center justify-between gap-gutter-sm">
          <button
            type="button"
            onClick={handleRemove}
            disabled={busy}
            className="inline-flex items-center gap-1 px-gutter-md py-2 rounded border border-light-outline-variant text-light-error font-label text-label-md hover:bg-light-error-container disabled:opacity-60"
          >
            <Icon name="delete_outline" className="text-body-md" />
            <span>Remove</span>
          </button>
          <Link
            to={`/centers/${center.id}`}
            className="inline-flex items-center justify-center px-gutter-md py-2 rounded bg-light-primary text-light-on-primary font-label text-label-md hover:opacity-95"
          >
            Book now
          </Link>
        </div>
      </div>
    </article>
  );
}
