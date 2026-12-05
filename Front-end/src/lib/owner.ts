import { useCallback, useEffect, useState } from 'react';
import { ownerCentersApi } from '../api/endpoints';
import type { BookingSlot, SportCenterResponse } from '../api/types';
import type { ChipTone } from '../components/StatusChips';
import { formatTimeRange } from './format';

/** Roles come from the login response; an account can hold more than one. */
export function isOwner(user: { roles: string[] } | null | undefined) {
  return !!user?.roles.includes('Owner');
}

export function isAdmin(user: { roles: string[] } | null | undefined) {
  return !!user?.roles.includes('Admin');
}

const OWNER_DATA_EVENT = 'sm:owner-data-changed';

/** Tells the owner sidebar (pending-refund badge) and open lists that owner data changed. */
export function announceOwnerDataChanged() {
  window.dispatchEvent(new Event(OWNER_DATA_EVENT));
}

export function onOwnerDataChanged(handler: () => void) {
  window.addEventListener(OWNER_DATA_EVENT, handler);
  return () => window.removeEventListener(OWNER_DATA_EVENT, handler);
}

/** The signed-in owner's centers, reloaded whenever owner data changes. */
export function useOwnerCenters() {
  const [centers, setCenters] = useState<SportCenterResponse[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setError(null);
    ownerCentersApi
      .mine(controller.signal)
      .then(setCenters)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [reloadKey]);

  const reload = useCallback(() => setReloadKey((k) => k + 1), []);
  useEffect(() => onOwnerDataChanged(reload), [reload]);

  return { centers, error, reload };
}

/** "18:00 – 20:00" from the earliest start to the latest end. */
export function ownerSlotRange(slots: BookingSlot[]) {
  const sorted = slots.filter((s) => s.startTime && s.endTime).sort((a, b) => a.startTime!.localeCompare(b.startTime!));
  if (sorted.length === 0) return '';
  return formatTimeRange(sorted[0].startTime!, sorted[sorted.length - 1].endTime!);
}

/** Chip tone for field and center status names sent by the API. */
export const STATUS_TONE: Record<string, ChipTone> = {
  Active: 'green',
  Maintenance: 'clay',
  Inactive: 'gray',
  Closed: 'gray',
  Suspended: 'red',
  Pending: 'pending',
  Rejected: 'red',
  Deleted: 'gray',
  OutOfStock: 'clay',
};

export function statusTone(status: string): ChipTone {
  return STATUS_TONE[status] ?? 'gray';
}
