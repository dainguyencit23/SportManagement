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

/** "Just now", "5m ago", "2h ago", "Yesterday", "3d ago", then dd/MM/yyyy after a week. */
export function formatRelative(value: string | null | undefined, now = new Date()) {
  // Notification times come from the API as UTC without a zone suffix.
  const date = parseUtc(value);
  if (!date) return '';
  const minutes = Math.floor((now.getTime() - date.getTime()) / 60000);
  if (minutes < 1) return 'Just now';
  if (minutes < 60) return `${minutes}m ago`;
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return `${hours}h ago`;
  const days = Math.floor(hours / 24);
  if (days === 1) return 'Yesterday';
  if (days < 7) return `${days}d ago`;
  return formatDate(date);
}

/**
 * Parses a UTC timestamp from the API. Values read back from SQL Server come without a "Z",
 * so a missing zone is treated as UTC (use only for fields the backend stores in UTC).
 */
export function parseUtc(value: string | null | undefined) {
  if (!value) return null;
  const hasZone = /[zZ]|[+-]\d{2}:?\d{2}$/.test(value);
  const date = new Date(hasZone ? value : `${value}Z`);
  return Number.isNaN(date.getTime()) ? null : date;
}

/** "14:32" in local time. */
export function formatClock(date: Date) {
  return `${String(date.getHours()).padStart(2, '0')}:${String(date.getMinutes()).padStart(2, '0')}`;
}

/** "05/12/2026 14:18" in local time. */
export function formatDateTime(date: Date) {
  return `${formatDate(date)} ${formatClock(date)}`;
}

/** Short booking reference shown to players, from the booking id: "#SM-1A2B3C4D". */
export function bookingReference(id: string) {
  return `#SM-${id.replace(/-/g, '').slice(0, 8).toUpperCase()}`;
}
