import { fieldsApi, sportCentersApi, timeSlotsApi } from '../api/endpoints';
import type { AvailableSlot, FieldResponse } from '../api/types';

export interface FieldContext {
  field: FieldResponse | null;
  centerName: string;
}

const fieldCache = new Map<string, Promise<FieldContext>>();
let slotsCache: Promise<Map<string, AvailableSlot>> | null = null;

/**
 * Field and center names for a hold or booking. Hold and booking DTOs carry only the field id,
 * so the screens look the names up (cached for the page session).
 */
export function loadFieldContext(fieldId: string): Promise<FieldContext> {
  let cached = fieldCache.get(fieldId);
  if (!cached) {
    cached = fieldsApi
      .get(fieldId)
      .then(async (field) => {
        const center = await sportCentersApi.get(field.sportCenterId).catch(() => null);
        return { field, centerName: center?.centerName ?? '' };
      })
      .catch(() => ({ field: null, centerName: '' }));
    fieldCache.set(fieldId, cached);
  }
  return cached;
}

/** All time slots by id, to show hold times (a hold has only slot ids). */
export function loadSlotMap(): Promise<Map<string, AvailableSlot>> {
  if (!slotsCache) {
    slotsCache = timeSlotsApi
      .all()
      .then((slots) => new Map(slots.map((slot) => [slot.slotId, slot])))
      .catch((error) => {
        slotsCache = null;
        throw error;
      });
  }
  return slotsCache;
}

/** Slot ids → time ranges sorted by start time. */
export function slotTimes(ids: string[], map: Map<string, AvailableSlot>) {
  return ids
    .map((id) => map.get(id))
    .filter((slot): slot is AvailableSlot => Boolean(slot))
    .sort((a, b) => a.startTime.localeCompare(b.startTime));
}

export function fieldLabel(field: FieldResponse | null) {
  if (!field) return 'Field';
  return field.fieldType ? `${field.fieldName} — ${field.fieldType}` : field.fieldName;
}
