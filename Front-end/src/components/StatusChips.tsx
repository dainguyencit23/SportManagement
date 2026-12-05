import { PaymentStatus, RefundStatus } from '../api/types';

/**
 * Status chip tones from the design system: most statuses are an 8px dot with dark text;
 * only action-needed states (Pending, Recovery required) get a filled background.
 */
export type ChipTone = 'green' | 'blue' | 'gray' | 'red' | 'clay' | 'pending' | 'recovery';

const DOT: Partial<Record<ChipTone, string>> = {
  green: 'bg-light-primary',
  blue: 'bg-status-blue-text',
  gray: 'bg-light-outline',
  red: 'bg-light-error',
  clay: 'bg-accent-clay',
};

const FILL: Partial<Record<ChipTone, string>> = {
  pending: 'bg-status-amber-bg text-status-amber-text',
  recovery: 'bg-status-orange-bg text-status-orange-text',
};

export function StatusChip({ label, tone, className = '', onDark = false }: { label: string; tone: ChipTone; className?: string; onDark?: boolean }) {
  const fill = FILL[tone];
  if (fill) {
    return <span className={`inline-flex items-center px-2.5 py-0.5 rounded-full font-label text-label-sm shrink-0 ${fill} ${className}`}>{label}</span>;
  }
  return (
    <span className={`inline-flex items-center gap-1.5 font-label text-label-sm shrink-0 ${onDark ? 'text-light-on-tertiary' : 'text-light-on-surface'} ${className}`}>
      <span className={`w-2 h-2 rounded-full ${onDark && tone === 'green' ? 'bg-accent-lime' : (DOT[tone] ?? DOT.gray)}`} aria-hidden="true" />
      {label}
    </span>
  );
}

const PAYMENT: Record<number, [string, ChipTone]> = {
  [PaymentStatus.Pending]: ['Pending', 'pending'],
  [PaymentStatus.Processing]: ['Processing', 'blue'],
  [PaymentStatus.Succeeded]: ['Succeeded', 'green'],
  [PaymentStatus.Failed]: ['Failed', 'red'],
  [PaymentStatus.Cancelled]: ['Cancelled', 'gray'],
};

const REFUND: Record<number, [string, ChipTone]> = {
  [RefundStatus.Pending]: ['Refund pending', 'pending'],
  [RefundStatus.Processing]: ['Processing', 'blue'],
  [RefundStatus.Succeeded]: ['Succeeded', 'green'],
  [RefundStatus.Failed]: ['Failed', 'red'],
  [RefundStatus.Approved]: ['Approved', 'green'],
  [RefundStatus.Rejected]: ['Rejected', 'red'],
};

export function paymentStatusLabel(status: number) {
  return PAYMENT[status]?.[0] ?? 'Unknown';
}

export function refundStatusLabel(status: number) {
  return REFUND[status]?.[0] ?? 'Unknown';
}

export function PaymentStatusChip({ status }: { status: number }) {
  const [label, tone] = PAYMENT[status] ?? ['Unknown', 'gray'];
  return <StatusChip label={label} tone={tone} />;
}

export function RefundStatusChip({ status }: { status: number }) {
  const [label, tone] = REFUND[status] ?? ['Unknown', 'gray'];
  return <StatusChip label={label} tone={tone} />;
}
