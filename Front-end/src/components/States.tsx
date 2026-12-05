import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import Icon from './Icon';

export function EmptyState({
  icon,
  title,
  message,
  action,
}: {
  icon: string;
  title: string;
  message: string;
  action?: { label: string; to: string };
}) {
  return (
    <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-xl flex flex-col items-center text-center gap-gutter-md">
      <span className="inline-flex items-center justify-center w-14 h-14 rounded-full bg-light-primary-container text-light-primary">
        <Icon name={icon} className="text-headline-lg" />
      </span>
      <div className="flex flex-col gap-1 max-w-sm">
        <h2 className="font-title text-title-lg text-light-on-surface">{title}</h2>
        <p className="font-body text-body-md text-light-on-surface-variant">{message}</p>
      </div>
      {action && (
        <Link to={action.to} className="inline-flex items-center justify-center px-gutter-lg py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg">
          {action.label}
        </Link>
      )}
    </section>
  );
}

export function ErrorState({ message, onRetry }: { message: string; onRetry?: () => void }) {
  return (
    <div role="alert" className="rounded-md border border-status-red-bg bg-light-error-container p-gutter-lg flex items-start gap-gutter-md">
      <Icon name="error" className="text-title-lg text-status-red-text shrink-0" />
      <div className="flex-1 flex flex-col gap-gutter-sm">
        <p className="font-body text-body-md text-light-on-error-container">{message}</p>
        {onRetry && (
          <button type="button" onClick={onRetry} className="self-start font-label text-label-md text-light-on-error-container underline">
            Try again
          </button>
        )}
      </div>
    </div>
  );
}

/** Skeleton block for loading states. */
export function Skeleton({ className = '' }: { className?: string }) {
  return <div className={`animate-pulse rounded-md bg-light-surface-container-low ${className}`} />;
}

export function Card({ children, className = '' }: { children: ReactNode; className?: string }) {
  return (
    <section className={`bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-lg ${className}`}>
      {children}
    </section>
  );
}
