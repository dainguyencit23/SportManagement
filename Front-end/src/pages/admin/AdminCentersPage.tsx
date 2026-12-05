import { useCallback, useEffect, useState, type ReactNode } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { adminCentersApi } from '../../api/endpoints';
import type { PagedResult, SportCenterResponse } from '../../api/types';
import CenterImage from '../../components/CenterImage';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { StatusPill, inputClass, smallButton, smallDangerButton, smallPrimaryButton } from '../../components/OwnerParts';
import Pagination from '../../components/Pagination';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { useUserNames } from '../../lib/admin';
import { formatRating } from '../../lib/format';

const STATUSES = ['Active', 'Inactive', 'Suspended', 'Closed'];

/** Stitch screen "admin_sport_center_management": every center in any status, with an inspect panel. */
export default function AdminCentersPage() {
  const [params, setParams] = useSearchParams();
  const status = params.get('status') ?? '';
  const selectedId = params.get('center');
  const [keywordInput, setKeywordInput] = useState('');
  const [keyword, setKeyword] = useState('');
  const [page, setPage] = useState(1);
  const [data, setData] = useState<PagedResult<SportCenterResponse> | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [detail, setDetail] = useState<SportCenterResponse | null>(null);
  const reload = useCallback(() => setReloadKey((k) => k + 1), []);
  const owners = useUserNames([...(data?.items.map((c) => c.ownerId) ?? []), detail?.ownerId]);

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setKeyword(keywordInput.trim());
      setPage(1);
    }, 350);
    return () => window.clearTimeout(timer);
  }, [keywordInput]);

  useEffect(() => {
    const controller = new AbortController();
    setData(null);
    setError(null);
    adminCentersApi
      .search({ keyword: keyword || undefined, status: status || undefined, pageNumber: page, pageSize: 10 }, controller.signal)
      .then(setData)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [keyword, status, page, reloadKey]);

  useEffect(() => {
    if (!selectedId) {
      setDetail(null);
      return;
    }
    const controller = new AbortController();
    setDetail(null);
    adminCentersApi
      .get(selectedId, controller.signal)
      .then(setDetail)
      .catch(() => setDetail(null));
    return () => controller.abort();
  }, [selectedId, reloadKey]);

  function select(id: string | null) {
    const next = new URLSearchParams(params);
    if (id) next.set('center', id);
    else next.delete('center');
    setParams(next, { replace: true });
  }

  function setStatus(value: string) {
    const next = new URLSearchParams(params);
    if (value) next.set('status', value);
    else next.delete('status');
    setParams(next, { replace: true });
    setPage(1);
  }

  return (
    <OwnerMain>
      <OwnerHeader title="Sport center management" subtitle="Inspect all registered sport centers across every status and manage suspensions." />

      <div className="grid grid-cols-1 xl:grid-cols-3 gap-gutter-xl items-start">
        <Card className="xl:col-span-2 flex flex-col gap-gutter-md">
          <div className="flex flex-wrap gap-gutter-sm">
            <input
              type="search"
              aria-label="Search sport centers"
              value={keywordInput}
              onChange={(e) => setKeywordInput(e.target.value)}
              placeholder="Search by name or address..."
              className={`flex-1 min-w-[200px] ${inputClass}`}
            />
            <select aria-label="Filter by status" value={status} onChange={(e) => setStatus(e.target.value)} className={inputClass}>
              <option value="">All statuses</option>
              {STATUSES.map((s) => (
                <option key={s} value={s}>
                  {s}
                </option>
              ))}
            </select>
          </div>

          {error && <ErrorState message={error} onRetry={reload} />}
          {!error && !data && [0, 1, 2].map((i) => <Skeleton key={i} className="h-12" />)}
          {data && data.items.length === 0 && <p className="font-body text-body-md text-light-on-surface-variant py-gutter-md">No sport centers match.</p>}
          {data && data.items.length > 0 && (
            <div className="overflow-x-auto">
              <table className="w-full text-left border-collapse min-w-[640px] [&_th]:pr-3 [&_td]:pr-3">
                <thead>
                  <tr className="border-b border-light-outline-variant font-label text-label-md text-light-on-surface-variant">
                    <th className="py-2.5">Sport center</th>
                    <th className="py-2.5">Owner</th>
                    <th className="py-2.5">Status</th>
                    <th className="py-2.5">Rating</th>
                    <th className="py-2.5 text-right">Actions</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-light-outline-variant font-body text-body-md">
                  {data.items.map((center) => (
                    <tr key={center.id} className={center.id === selectedId ? 'bg-light-surface-container-low' : ''}>
                      <td className="py-3">
                        <button type="button" onClick={() => select(center.id)} className="text-left">
                          <div className="font-label text-label-lg text-light-on-surface hover:text-light-primary">{center.centerName}</div>
                          <div className="font-body text-body-sm text-light-on-surface-variant">{center.fullAddress || center.address}</div>
                        </button>
                      </td>
                      <td className="py-3">{center.ownerId ? (owners[center.ownerId] ?? '…') : '—'}</td>
                      <td className="py-3">
                        <StatusPill status={center.status} />
                      </td>
                      <td className="py-3 tabular-nums whitespace-nowrap">
                        ★ {formatRating(center.averageRating)} ({center.reviewCount})
                      </td>
                      <td className="py-3">
                        <div className="flex justify-end gap-2">
                          {center.status === 'Active' && (
                            <Link to={`/admin/centers/${center.id}/suspend`} className={smallDangerButton}>
                              Suspend
                            </Link>
                          )}
                          {center.status === 'Suspended' && (
                            <Link to={`/admin/centers/${center.id}/suspend`} className={smallPrimaryButton}>
                              Reactivate
                            </Link>
                          )}
                          {center.status !== 'Active' && center.status !== 'Suspended' && (
                            <button type="button" onClick={() => select(center.id)} className={smallButton}>
                              Inspect
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          {data && <Pagination page={page} totalPages={data.totalPages} onChange={setPage} />}
        </Card>

        <Card className="flex flex-col gap-gutter-md">
          {!selectedId && <p className="font-body text-body-md text-light-on-surface-variant">Select a sport center to inspect it.</p>}
          {selectedId && !detail && <Skeleton className="h-64" />}
          {detail && (
            <>
              <div className="h-40 rounded overflow-hidden">
                <CenterImage src={detail.thumbnailUrl} alt={detail.centerName} icon="stadium" />
              </div>
              <div className="flex items-start justify-between gap-gutter-sm">
                <div className="min-w-0">
                  <h2 className="font-headline text-headline-md uppercase tracking-wide text-light-on-surface">{detail.centerName}</h2>
                  <p className="font-body text-body-sm text-light-on-surface-variant">{detail.fullAddress || detail.address}</p>
                </div>
                <StatusPill status={detail.status} />
              </div>
              {detail.description && <p className="font-body text-body-md text-light-on-surface">{detail.description}</p>}
              <dl className="flex flex-col divide-y divide-light-outline-variant">
                <Row label="Owner">
                  {detail.ownerId ? (
                    <Link to={`/admin/users/${detail.ownerId}`} className="text-light-primary hover:underline">
                      {owners[detail.ownerId] ?? '…'}
                    </Link>
                  ) : (
                    '—'
                  )}
                </Row>
                <Row label="Fields">{`${detail.fields?.length ?? 0} field${detail.fields?.length === 1 ? '' : 's'}`}</Row>
                <Row label="Rating">{`★ ${formatRating(detail.averageRating)} (${detail.reviewCount} review${detail.reviewCount === 1 ? '' : 's'})`}</Row>
              </dl>
              {(detail.status === 'Active' || detail.status === 'Suspended') && (
                <Link
                  to={`/admin/centers/${detail.id}/suspend`}
                  className={`${detail.status === 'Active' ? smallDangerButton : smallPrimaryButton} py-2 justify-center`}
                >
                  {detail.status === 'Active' ? 'Suspend center' : 'Reactivate center'}
                </Link>
              )}
            </>
          )}
        </Card>
      </div>
    </OwnerMain>
  );
}

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="py-2 flex items-center justify-between gap-gutter-md">
      <dt className="font-body text-body-sm text-light-on-surface-variant">{label}</dt>
      <dd className="font-label text-label-md text-light-on-surface text-right">{children}</dd>
    </div>
  );
}
