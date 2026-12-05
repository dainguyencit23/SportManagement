import type { ReactNode } from 'react';
import { StatusChip, type ChipTone } from './StatusChips';

export function SlotChip({ children }: { children: ReactNode }) {
  return (
    <span className="px-2.5 py-1 rounded border border-light-outline-variant bg-light-surface-container-lowest text-light-on-surface font-title text-title-md tabular-nums">
      {children}
    </span>
  );
}

/** Label on the left, value on the right (booking summary rows). */
export function SummaryRow({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex items-start justify-between gap-gutter-md py-1.5 border-b border-light-outline-variant last:border-b-0">
      <span className="font-body text-body-md text-light-on-surface-variant shrink-0">{label}</span>
      <span className="font-label text-label-md text-light-on-surface tabular-nums text-right">{children}</span>
    </div>
  );
}

const BOOKING_STATUS: Record<number, [string, ChipTone]> = {
  1: ['Pending', 'pending'],
  2: ['Confirmed', 'green'],
  3: ['Recovery required', 'recovery'],
  4: ['Completed', 'blue'],
  5: ['Cancelled', 'gray'],
  6: ['Expired', 'gray'],
  7: ['No-show', 'gray'],
};

export function BookingStatusChip({ status, onDark = false }: { status: number; onDark?: boolean }) {
  const [label, tone] = BOOKING_STATUS[status] ?? ['Unknown', 'gray'];
  return <StatusChip label={label} tone={tone} onDark={onDark} />;
}
