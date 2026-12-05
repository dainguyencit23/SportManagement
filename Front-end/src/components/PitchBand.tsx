import type { ReactNode } from 'react';

/** Deep pitch-green header band with faint white pitch lines (design system signature element). */
export default function PitchBand({ children, className = '' }: { children: ReactNode; className?: string }) {
  return (
    <section className={`relative overflow-hidden bg-light-primary text-light-on-primary px-page-margin py-gutter-xl flex flex-col gap-gutter-md ${className}`}>
      <svg
        className="absolute inset-0 w-full h-full pointer-events-none opacity-15"
        viewBox="0 0 800 260"
        preserveAspectRatio="xMidYMid slice"
        aria-hidden="true"
      >
        <line x1="400" y1="0" x2="400" y2="260" stroke="#FFFFFF" strokeWidth="2" />
        <circle cx="400" cy="130" r="56" fill="none" stroke="#FFFFFF" strokeWidth="2" />
        <circle cx="400" cy="130" r="4" fill="#FFFFFF" />
        <rect x="0" y="55" width="90" height="150" fill="none" stroke="#FFFFFF" strokeWidth="2" />
        <rect x="710" y="55" width="90" height="150" fill="none" stroke="#FFFFFF" strokeWidth="2" />
      </svg>
      <div className="relative z-10 flex flex-col gap-gutter-md">{children}</div>
    </section>
  );
}
