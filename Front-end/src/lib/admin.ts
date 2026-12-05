import { useEffect, useState } from 'react';
import { adminUsersApi } from '../api/endpoints';

/** Looks up user names for the given ids (owners of sport centers); unknown ids stay missing. */
export function useUserNames(ids: (string | null | undefined)[]) {
  const [names, setNames] = useState<Record<string, string>>({});
  const key = [...new Set(ids.filter((id): id is string => !!id))].sort().join(',');

  useEffect(() => {
    if (!key) return;
    const missing = key.split(',').filter((id) => !(id in names));
    if (missing.length === 0) return;
    let cancelled = false;
    Promise.all(missing.map((id) => adminUsersApi.get(id).then((u) => [id, u.name] as const).catch(() => [id, '—'] as const))).then((pairs) => {
      if (!cancelled) setNames((current) => ({ ...current, ...Object.fromEntries(pairs) }));
    });
    return () => {
      cancelled = true;
    };
    // `names` is read only to skip ids already loaded.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key]);

  return names;
}

// The portal sidebar listens to the owner-data event, so admin screens reuse it to refresh the approval badge.
export { announceOwnerDataChanged as announceAdminDataChanged } from './owner';
