import type { ReactNode } from 'react';

/** Match-ticket card from the design system: dark header band, body, perforated tear line and stub. */
export function Ticket({ children, className = '' }: { children: ReactNode; className?: string }) {
  return <article className={`bg-light-surface-container-lowest rounded-md border border-light-outline-variant overflow-hidden ${className}`}>{children}</article>;
}

/** Dark band with the large monospaced booking code and the status chip. */
export function TicketHeader({ label = 'Booking code', code, status }: { label?: string; code: string; status?: ReactNode }) {
  return (
    <div className="bg-light-tertiary text-light-on-tertiary px-gutter-lg py-gutter-md flex items-center justify-between gap-gutter-md">
      <div className="min-w-0">
        <div className="font-label text-label-sm uppercase tracking-wider opacity-80">{label}</div>
        <div className="font-mono text-mono-lg text-light-on-tertiary tabular-nums">{code}</div>
      </div>
      {status && <div className="shrink-0">{status}</div>}
    </div>
  );
}

/** Perforated tear line with half-circle notches on both edges. */
export function TearLine() {
  return (
    <div className="relative flex items-center px-gutter-lg py-2" aria-hidden="true">
      <span className="w-4 h-4 rounded-full bg-light-surface border border-light-outline-variant -ml-6 shrink-0" />
      <div className="flex-1 border-t-2 border-dashed border-light-outline-variant mx-2" />
      <span className="w-4 h-4 rounded-full bg-light-surface border border-light-outline-variant -mr-6 shrink-0" />
    </div>
  );
}

/** Bottom stub of the ticket (total, check-in code, QR). */
export function TicketStub({ children, className = '' }: { children: ReactNode; className?: string }) {
  return <div className={`p-gutter-lg flex items-center justify-between gap-gutter-md bg-light-surface-container-low ${className}`}>{children}</div>;
}

/** Decorative QR-style mark on the stub; it is not a scannable code. */
export function QrMark({ className = '', label }: { className?: string; label: string }) {
  return (
    <svg className={`w-16 h-16 shrink-0 ${className}`} viewBox="0 0 100 100" role="img" aria-label={label}>
      <rect x="4" y="4" width="28" height="28" fill="none" stroke="currentColor" strokeWidth="6" />
      <rect x="12" y="12" width="12" height="12" fill="currentColor" />
      <rect x="68" y="4" width="28" height="28" fill="none" stroke="currentColor" strokeWidth="6" />
      <rect x="76" y="12" width="12" height="12" fill="currentColor" />
      <rect x="4" y="68" width="28" height="28" fill="none" stroke="currentColor" strokeWidth="6" />
      <rect x="12" y="76" width="12" height="12" fill="currentColor" />
      <rect x="42" y="42" width="16" height="16" fill="currentColor" />
      <rect x="68" y="68" width="24" height="10" fill="currentColor" />
    </svg>
  );
}
