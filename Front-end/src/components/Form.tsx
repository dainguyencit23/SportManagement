import type { InputHTMLAttributes, ReactNode } from 'react';
import Icon from './Icon';

/** Electric-lime call to action: the design system allows one per screen, for its main action. */
export const ctaButton =
  'inline-flex items-center justify-center gap-gutter-sm px-gutter-lg py-2.5 rounded bg-accent-lime text-on-accent-lime font-label text-label-lg hover:opacity-95 transition-colors duration-state-change disabled:opacity-60 disabled:cursor-not-allowed';

export const primaryButton =
  'inline-flex items-center justify-center gap-gutter-sm px-gutter-lg py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:opacity-95 transition-colors duration-state-change disabled:opacity-60 disabled:cursor-not-allowed';

export const outlineButton =
  'inline-flex items-center justify-center gap-gutter-sm px-gutter-lg py-2.5 rounded border border-light-outline-variant bg-light-surface-container-lowest text-light-on-surface font-label text-label-lg hover:bg-light-surface-container-low transition-colors duration-state-change disabled:opacity-60';

interface TextFieldProps extends InputHTMLAttributes<HTMLInputElement> {
  label: string;
  /** Red message under the field. */
  error?: string | null;
  /** Green message under the field, for example "Phone number is available". */
  ok?: string | null;
  hint?: ReactNode;
}

/** Labelled input with the Stitch error and success states. */
export function TextField({ label, error, ok, hint, id, className = '', ...input }: TextFieldProps) {
  const fieldId = id ?? `f-${label.toLowerCase().replace(/[^a-z0-9]+/g, '-')}`;
  const messageId = `${fieldId}-msg`;
  const border = error
    ? 'border-light-error focus:border-light-error focus:ring-light-error'
    : 'border-light-outline-variant focus:border-light-primary focus:ring-light-primary';
  return (
    <label htmlFor={fieldId} className="flex flex-col gap-1.5">
      <span className="font-label text-label-md text-light-on-surface">{label}</span>
      <input
        id={fieldId}
        aria-invalid={error ? true : undefined}
        aria-describedby={error || ok || hint ? messageId : undefined}
        className={`w-full rounded border bg-light-surface-container-lowest px-gutter-md py-2.5 font-body text-body-md text-light-on-surface placeholder:text-light-outline focus:ring-1 read-only:bg-light-surface-container-low read-only:text-light-on-surface-variant ${border} ${className}`}
        {...input}
      />
      {error ? (
        <span id={messageId} role="alert" className="inline-flex items-center gap-1 font-label text-label-sm text-light-error">
          <Icon name="error" className="text-body-md" />
          {error}
        </span>
      ) : ok ? (
        <span id={messageId} className="inline-flex items-center gap-1 font-label text-label-sm text-light-primary">
          <Icon name="check_circle" className="text-body-md" />
          {ok}
        </span>
      ) : hint ? (
        <span id={messageId} className="font-body text-body-sm text-light-on-surface-variant">
          {hint}
        </span>
      ) : null}
    </label>
  );
}

export function FormAlert({ children, tone = 'error' }: { children: ReactNode; tone?: 'error' | 'success' }) {
  const style =
    tone === 'error'
      ? 'bg-light-error-container text-light-on-error-container'
      : 'bg-status-green-bg text-status-green-text';
  return (
    <p role={tone === 'error' ? 'alert' : 'status'} className={`flex items-start gap-gutter-sm rounded px-gutter-md py-2 font-body text-body-md ${style}`}>
      <Icon name={tone === 'error' ? 'error' : 'check_circle'} className="text-title-md shrink-0" />
      <span>{children}</span>
    </p>
  );
}

/** Same rules as the backend PasswordPolicy: 8–128 characters with at least one letter and one digit. */
export function passwordProblem(password: string) {
  if (password.length < 8) return 'Password must be at least 8 characters long.';
  if (password.length > 128) return 'Password must not exceed 128 characters.';
  if (!/[A-Za-z]/.test(password) || !/\d/.test(password)) return 'Password must contain at least one letter and one digit.';
  return null;
}
