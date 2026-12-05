import { useEffect, useMemo, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { fieldsApi, sportCentersApi } from '../../api/endpoints';
import type { FieldResponse, PagedResult, SportCenterResponse } from '../../api/types';
import CenterImage from '../../components/CenterImage';
import FavoriteButton from '../../components/FavoriteButton';
import PitchBand from '../../components/PitchBand';
import Icon from '../../components/Icon';
import Pagination from '../../components/Pagination';
import { EmptyState, ErrorState, Skeleton } from '../../components/States';
import { formatMoney, formatRating } from '../../lib/format';
import { SPORTS, sportIcon } from '../../lib/sports';
import { useFavorites } from '../../lib/useFavorites';

const PAGE_SIZE = 10;

interface CenterSummary {
  minPrice: number | null;
  sports: string[];
}

/** Stitch screen "player_home_find_a_center". */
export default function HomePage() {
  const [searchParams] = useSearchParams();
  const searchRef = useRef<HTMLInputElement>(null);
  const [keyword, setKeyword] = useState('');
  const [debouncedKeyword, setDebouncedKeyword] = useState('');
  const [sport, setSport] = useState<string>('all');
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<PagedResult<SportCenterResponse> | null>(null);
  const [summaries, setSummaries] = useState<Record<string, CenterSummary>>({});
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const { findByCenter, toggle } = useFavorites();

  useEffect(() => {
    if (searchParams.get('focus') === 'search') searchRef.current?.focus();
  }, [searchParams]);

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedKeyword(keyword.trim());
      setPage(1);
    }, 300);
    return () => clearTimeout(timer);
  }, [keyword]);

  useEffect(() => {
    const controller = new AbortController();
    setResult(null);
    setError(null);
    sportCentersApi
      .search(debouncedKeyword, page, PAGE_SIZE, controller.signal)
      .then(async (data) => {
        setResult(data);
        // ASSUMPTION: The center list API has no price or sport type, so each center's fields are loaded
        // to show "From ... / slot" and to filter by sport (see the notes in Front-end/README.md).
        const entries = await Promise.all(
          data.items.map(async (center) => {
            try {
              const fields = await fieldsApi.byCenter(center.id, controller.signal);
              return [center.id, summarize(fields.items)] as const;
            } catch {
              return [center.id, { minPrice: null, sports: [] }] as const;
            }
          }),
        );
        setSummaries(Object.fromEntries(entries));
      })
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [debouncedKeyword, page, reloadKey]);

  const visibleCenters = useMemo(() => {
    if (!result) return [];
    if (sport === 'all') return result.items;
    return result.items.filter((center) => summaries[center.id]?.sports.includes(sport));
  }, [result, sport, summaries]);

  return (
    <main className="flex-1 pb-24 flex flex-col gap-gutter-lg">
      <PitchBand>
        <div className="flex flex-col gap-gutter-xs">
          <h1 className="font-display text-display-lg-mobile uppercase tracking-wider text-light-on-primary text-balance">Find a sports center</h1>
          <p className="font-body text-body-md text-light-on-primary opacity-90 text-pretty">
            Book football pitches, badminton halls, tennis &amp; pickleball courts across Vietnam.
          </p>
        </div>

        <label className="flex flex-col gap-1.5 w-full">
          <span className="sr-only">Search centers</span>
          <div className="relative flex items-center">
            <Icon name="search" className="absolute left-3 text-light-on-surface-variant text-title-md pointer-events-none" />
            <input
              ref={searchRef}
              type="search"
              value={keyword}
              onChange={(e) => setKeyword(e.target.value)}
              placeholder="Search by center name or address..."
              className="w-full rounded-md border border-light-outline-variant bg-light-surface-container-lowest pl-10 pr-gutter-md py-2.5 font-body text-body-md text-light-on-surface placeholder:text-light-on-surface-variant focus:border-light-primary focus:ring-1 focus:ring-light-primary"
            />
          </div>
        </label>

        <div className="flex items-center gap-gutter-sm overflow-x-auto pb-1" role="group" aria-label="Filter by sport">
          <SportChip active={sport === 'all'} onClick={() => setSport('all')} label="All sports" />
          {SPORTS.map((item) => (
            <SportChip key={item.value} active={sport === item.value} onClick={() => setSport(item.value)} label={item.label} icon={item.icon} />
          ))}
        </div>
      </PitchBand>

      <div className="px-page-margin flex flex-col gap-gutter-lg">
      {error && <ErrorState message={error} onRetry={() => setReloadKey((k) => k + 1)} />}

      {!error && !result && (
        <section className="grid grid-cols-1 md:grid-cols-2 gap-gutter-lg">
          {[0, 1, 2, 3].map((i) => (
            <Skeleton key={i} className="h-72" />
          ))}
        </section>
      )}

      {result && (
        <>
          <div className="flex items-center justify-between">
            <span className="font-label text-label-md text-light-on-surface-variant tabular-nums">
              Showing {visibleCenters.length} of {result.totalCount} centers
            </span>
          </div>

          {visibleCenters.length === 0 ? (
            <EmptyState
              icon="travel_explore"
              title="No centers found"
              message={sport === 'all' ? 'Try another name or address.' : 'No center on this page has this sport. Try another sport or page.'}
            />
          ) : (
            <section className="grid grid-cols-1 md:grid-cols-2 gap-gutter-lg items-stretch">
              {visibleCenters.map((center) => (
                <CenterCard
                  key={center.id}
                  center={center}
                  summary={summaries[center.id]}
                  isFavorite={Boolean(findByCenter(center.id))}
                  onToggleFavorite={() => toggle(center.id)}
                />
              ))}
            </section>
          )}

          <Pagination page={result.pageNumber} totalPages={result.totalPages} onChange={setPage} />
        </>
      )}
      </div>
    </main>
  );
}

function summarize(fields: FieldResponse[]): CenterSummary {
  const prices = fields.map((field) => field.pricePerSlot);
  return {
    minPrice: prices.length ? Math.min(...prices) : null,
    sports: [...new Set(fields.map((field) => SPORTS.find((s) => field.fieldType.includes(s.value))?.value ?? field.fieldType))],
  };
}

function SportChip({ active, onClick, label, icon }: { active: boolean; onClick: () => void; label: string; icon?: string }) {
  return (
    <button
      type="button"
      aria-pressed={active}
      onClick={onClick}
      className={`shrink-0 inline-flex items-center gap-gutter-xs px-gutter-md py-1.5 rounded-full transition-colors duration-state-change ${
        active
          ? 'bg-light-surface-container-lowest text-light-primary border border-light-surface-container-lowest'
          : 'bg-light-surface-container-lowest text-light-on-surface border border-light-outline-variant hover:bg-light-surface-container-low'
      }`}
    >
      {icon && <Icon name={icon} className="text-body-md text-light-primary" />}
      <span className="font-label text-label-md">{label}</span>
    </button>
  );
}

function CenterCard({
  center,
  summary,
  isFavorite,
  onToggleFavorite,
}: {
  center: SportCenterResponse;
  summary?: CenterSummary;
  isFavorite: boolean;
  onToggleFavorite: () => Promise<void>;
}) {
  const mainSport = summary?.sports[0];
  return (
    <article className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm overflow-hidden flex flex-col h-full">
      <div className="relative aspect-video bg-light-surface-container-low overflow-hidden">
        <CenterImage src={center.thumbnailUrl} alt={center.centerName} icon={mainSport ? sportIcon(mainSport) : 'stadium'} />
        <FavoriteButton isFavorite={isFavorite} onToggle={onToggleFavorite} className="absolute top-3 right-3" />
        {summary && summary.sports.length > 0 && (
          <span className="absolute bottom-3 left-3 inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full bg-light-surface-container-lowest text-light-on-surface border border-light-outline-variant font-label text-label-sm">
            <span className="w-2 h-2 rounded-full bg-light-primary" aria-hidden="true" />
            {summary.sports.join(' · ')}
          </span>
        )}
      </div>
      <div className="p-gutter-lg flex-1 flex flex-col justify-between gap-gutter-md">
        <div className="flex flex-col gap-gutter-xs">
          <div className="flex items-start justify-between gap-gutter-sm">
            <Link to={`/centers/${center.id}`} className="font-title text-title-md text-light-on-surface hover:text-light-primary transition-colors">
              {center.centerName}
            </Link>
            <div className="inline-flex items-center gap-1 shrink-0">
              <Icon name="star" filled className="text-body-md text-status-amber-text" />
              <span className="font-label text-label-md text-light-on-surface tabular-nums">{formatRating(center.averageRating)}</span>
              <span className="font-body text-body-sm text-light-on-surface-variant tabular-nums">({center.reviewCount})</span>
            </div>
          </div>
          <p className="font-body text-body-sm text-light-on-surface-variant flex items-center gap-1">
            <Icon name="location_on" className="text-body-md text-light-outline shrink-0" />
            <span>{center.fullAddress || center.address}</span>
          </p>
        </div>
        <div className="pt-gutter-sm border-t border-light-surface-container-low flex items-center justify-between gap-gutter-sm">
          <div>
            {summary?.minPrice != null ? (
              <>
                <span className="font-body text-body-sm text-light-on-surface-variant">From </span>
                <span className="font-headline text-headline-md text-light-primary tabular-nums">{formatMoney(summary.minPrice)}</span>
                <span className="font-body text-body-sm text-light-on-surface-variant"> / slot</span>
              </>
            ) : (
              <span className="font-body text-body-sm text-light-on-surface-variant">{summary ? 'No fields yet' : '…'}</span>
            )}
          </div>
          <Link
            to={`/centers/${center.id}`}
            className="inline-flex items-center justify-center px-gutter-md py-2 rounded bg-light-primary text-light-on-primary font-label text-label-md hover:opacity-95 transition-colors duration-state-change"
          >
            View center
          </Link>
        </div>
      </div>
    </article>
  );
}
