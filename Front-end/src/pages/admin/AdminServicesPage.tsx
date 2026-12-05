import { useEffect, useState } from 'react';
import { adminCentersApi, adminServicesApi } from '../../api/endpoints';
import type { ServiceResponse, SportCenterResponse } from '../../api/types';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { StatusPill, inputClass } from '../../components/OwnerParts';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { formatMoney } from '../../lib/format';

const STATUSES = [
  { value: 'Active', label: 'Active' },
  { value: 'Inactive', label: 'Inactive' },
  { value: 'OutOfStock', label: 'Out of stock' },
];

/**
 * Stitch screen "admin_service_catalog", read-only: every sport center's add-on services.
 * Owners create and edit services and choose which fields offer them; admins only review them.
 */
export default function AdminServicesPage() {
  const [centers, setCenters] = useState<SportCenterResponse[]>([]);
  const [centerId, setCenterId] = useState('');
  const [status, setStatus] = useState('');
  const [keywordInput, setKeywordInput] = useState('');
  const [keyword, setKeyword] = useState('');
  const [items, setItems] = useState<ServiceResponse[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    adminCentersApi
      .search({ pageSize: 100 })
      .then((page) => setCenters(page.items))
      .catch(() => setCenters([]));
  }, []);

  useEffect(() => {
    const timer = window.setTimeout(() => setKeyword(keywordInput.trim()), 350);
    return () => window.clearTimeout(timer);
  }, [keywordInput]);

  useEffect(() => {
    const controller = new AbortController();
    setItems(null);
    setError(null);
    adminServicesApi
      .list({ status: status || undefined, sportCenterId: centerId || undefined, keyword: keyword || undefined }, controller.signal)
      .then(setItems)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [status, centerId, keyword, reloadKey]);

  return (
    <OwnerMain>
      <OwnerHeader
        title="Service catalog"
        subtitle="Add-on services of every sport center. Owners manage their own services and choose which fields offer them."
      />
      <Card className="flex flex-col gap-gutter-md">
        <div className="flex flex-wrap gap-gutter-sm">
          <select aria-label="Filter by sport center" value={centerId} onChange={(e) => setCenterId(e.target.value)} className={inputClass}>
            <option value="">All sport centers</option>
            {centers.map((c) => (
              <option key={c.id} value={c.id}>
                {c.centerName}
              </option>
            ))}
          </select>
          <select aria-label="Filter by status" value={status} onChange={(e) => setStatus(e.target.value)} className={inputClass}>
            <option value="">All statuses</option>
            {STATUSES.map((s) => (
              <option key={s.value} value={s.value}>
                {s.label}
              </option>
            ))}
          </select>
          <input
            type="search"
            aria-label="Search services"
            value={keywordInput}
            onChange={(e) => setKeywordInput(e.target.value)}
            placeholder="Search service or center..."
            className={`flex-1 min-w-[200px] ${inputClass}`}
          />
        </div>
        {error && <ErrorState message={error} onRetry={() => setReloadKey((k) => k + 1)} />}
        {!error && !items && [0, 1, 2].map((i) => <Skeleton key={i} className="h-12" />)}
        {items && items.length === 0 && <p className="font-body text-body-md text-light-on-surface-variant py-gutter-md">No services match these filters.</p>}
        {items && items.length > 0 && (
          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse min-w-[720px] [&_th]:pr-3 [&_td]:pr-3">
              <thead>
                <tr className="border-b border-light-outline-variant font-label text-label-md text-light-on-surface-variant">
                  <th className="py-2.5">Service</th>
                  <th className="py-2.5">Sport center</th>
                  <th className="py-2.5">Type</th>
                  <th className="py-2.5">Price</th>
                  <th className="py-2.5">Fields</th>
                  <th className="py-2.5">Status</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-light-outline-variant font-body text-body-md">
                {items.map((service) => (
                  <tr key={service.id}>
                    <td className="py-3">
                      <div className="font-label text-label-lg text-light-on-surface">{service.serviceName}</div>
                      {service.description && <div className="font-body text-body-sm text-light-on-surface-variant">{service.description}</div>}
                    </td>
                    <td className="py-3">
                      {service.sportCenterName ?? <span className="text-light-on-surface-variant italic">Legacy (old bookings only)</span>}
                    </td>
                    <td className="py-3">{service.type ?? '—'}</td>
                    <td className="py-3 font-headline text-title-md tabular-nums whitespace-nowrap">{formatMoney(service.price)}</td>
                    <td className="py-3 tabular-nums">{service.fieldIds.length}</td>
                    <td className="py-3">
                      <StatusPill status={service.status} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        {items && (
          <span className="font-body text-body-sm text-light-on-surface-variant tabular-nums">
            {items.length} service{items.length === 1 ? '' : 's'}
          </span>
        )}
      </Card>
    </OwnerMain>
  );
}
