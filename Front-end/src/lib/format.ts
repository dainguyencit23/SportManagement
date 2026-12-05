// Formatting rules from the design system: "300,000 ₫", dd/MM/yyyy, 24-hour "18:00 – 19:00".

export function formatMoney(value: number | null | undefined) {
  if (value === null || value === undefined) return '—';
  return `${Math.round(value).toLocaleString('en-US')} ₫`;
}

/** "18:00:00" → "18:00" */
export function formatTime(value: string) {
  return value.slice(0, 5);
}

export function formatTimeRange(start: string, end: string) {
  return `${formatTime(start)} – ${formatTime(end)}`;
}

export function formatDate(value: string | Date) {
  const date = typeof value === 'string' ? new Date(value) : value;
  if (Number.isNaN(date.getTime())) return '';
  const dd = String(date.getDate()).padStart(2, '0');
  const mm = String(date.getMonth() + 1).padStart(2, '0');
  return `${dd}/${mm}/${date.getFullYear()}`;
}

/** Today in local time as "yyyy-MM-dd", the format the availability APIs expect. */
export function todayIso() {
  const now = new Date();
  const mm = String(now.getMonth() + 1).padStart(2, '0');
  const dd = String(now.getDate()).padStart(2, '0');
  return `${now.getFullYear()}-${mm}-${dd}`;
}

export function formatRating(value: number | null | undefined) {
  return value === null || value === undefined ? 'New' : value.toFixed(1);
}

export function initials(name: string) {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]!.toUpperCase())
    .join('');
}

/** True when the slot on this date has already started (local time), so it shows as "Past" instead of "Booked". */
export function isPastSlot(date: string, startTime: string) {
  if (date !== todayIso()) return date < todayIso();
  const [h, m] = startTime.split(':').map(Number);
  const now = new Date();
  return h! * 60 + (m ?? 0) <= now.getHours() * 60 + now.getMinutes();
}
