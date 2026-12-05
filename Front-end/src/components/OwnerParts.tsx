import { useState, type FormEvent, type ReactNode } from 'react';
import { statusTone } from '../lib/owner';
import { StatusChip } from './StatusChips';

export const inputClass =
  'rounded border border-light-outline-variant bg-light-surface-container-lowest px-gutter-md py-2 font-body text-body-md text-light-on-surface placeholder:text-light-outline focus:border-light-primary focus:ring-1 focus:ring-light-primary';

export const smallButton =
  'inline-flex items-center justify-center gap-1 px-2.5 py-1 rounded border border-light-outline-variant bg-light-surface-container-lowest font-label text-label-sm text-light-on-surface hover:bg-light-surface-container-low disabled:opacity-60 disabled:cursor-not-allowed';

export const smallDangerButton =
  'inline-flex items-center justify-center gap-1 px-2.5 py-1 rounded border border-light-error text-light-error font-label text-label-sm hover:bg-light-error-container disabled:opacity-60 disabled:cursor-not-allowed';

export const smallPrimaryButton =
  'inline-flex items-center justify-center gap-1 px-2.5 py-1 rounded bg-light-primary text-light-on-primary font-label text-label-sm hover:opacity-95 disabled:opacity-60 disabled:cursor-not-allowed';

/** Chip for status names sent as strings (fields, centers). */
export function StatusPill({ status }: { status: string }) {
  return <StatusChip label={status} tone={statusTone(status)} />;
}

/** Labelled select used in owner filters and forms. */
export function SelectField({
  label,
  value,
  onChange,
  children,
  className = '',
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  children: ReactNode;
  className?: string;
}) {
  return (
    <label className={`flex flex-col gap-1.5 ${className}`}>
      <span className="font-label text-label-md text-light-on-surface">{label}</span>
      <select value={value} onChange={(e) => onChange(e.target.value)} className={inputClass}>
        {children}
      </select>
    </label>
  );
}

/**
 * Inline "reason" step for actions the API requires a reason for (reject, cancel, report issue).
 * Calls onSubmit with the trimmed text; the API accepts 1–500 characters.
 */
export function ReasonForm({
  label,
  placeholder,
  submitLabel,
  danger = false,
  busy = false,
  onSubmit,
  onCancel,
}: {
  label: string;
  placeholder?: string;
  submitLabel: string;
  danger?: boolean;
  busy?: boolean;
  onSubmit: (reason: string) => void;
  onCancel: () => void;
}) {
  const [text, setText] = useState('');
  const trimmed = text.trim();
  function submit(event: FormEvent) {
    event.preventDefault();
    if (trimmed) onSubmit(trimmed);
  }
  return (
    <form onSubmit={submit} className="flex flex-col gap-2 rounded bg-light-surface-container-low p-gutter-md">
      <label className="flex flex-col gap-1.5">
        <span className="font-label text-label-md text-light-on-surface">{label}</span>
        <textarea
          rows={2}
          maxLength={500}
          value={text}
          autoFocus
          placeholder={placeholder}
          onChange={(e) => setText(e.target.value)}
          className={`${inputClass} text-body-sm`}
        />
      </label>
      <div className="flex items-center justify-between gap-2">
        <span className="font-body text-body-sm text-light-on-surface-variant tabular-nums">{text.length}/500</span>
        <div className="flex gap-2">
          <button type="button" onClick={onCancel} className={smallButton}>
            Back
          </button>
          <button type="submit" disabled={!trimmed || busy} className={danger ? `${smallDangerButton} bg-light-surface-container-lowest` : smallPrimaryButton}>
            {busy ? 'Working…' : submitLabel}
          </button>
        </div>
      </div>
    </form>
  );
}

/** One cell of the Overview scoreboard strip (dark band, large condensed number). */
export function StatCard({
  label,
  value,
  valueClass = 'text-light-on-tertiary',
  footer,
}: {
  label: string;
  value: ReactNode;
  valueClass?: string;
  footer?: ReactNode;
}) {
  const shown = typeof value === 'number' ? String(value).padStart(2, '0') : value;
  return (
    <div className="sm:px-gutter-lg sm:first:pl-0 sm:last:pr-0 flex flex-col gap-1">
      <span className="font-label text-label-sm uppercase tracking-wider text-light-on-tertiary/70">{label}</span>
      <span className={`font-display text-display-lg tabular-nums ${valueClass}`}>{shown}</span>
      {footer}
    </div>
  );
}
