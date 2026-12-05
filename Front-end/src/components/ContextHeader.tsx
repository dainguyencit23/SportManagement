import type { ReactNode } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import Icon from './Icon';

interface ContextHeaderProps {
  title: string;
  subtitle?: ReactNode;
  backTo?: string;
  backLabel?: string;
  action?: ReactNode;
}

/** Sticky header with a back button, used by detail screens. */
export default function ContextHeader({ title, subtitle, backTo, backLabel = 'Back', action }: ContextHeaderProps) {
  const navigate = useNavigate();
  const backClass =
    'inline-flex items-center justify-center w-9 h-9 rounded-full hover:bg-light-surface-container-low text-light-on-surface transition-colors shrink-0';

  return (
    <header className="sticky top-0 z-30 bg-light-surface-container-lowest border-b border-light-surface-variant px-page-margin py-3 flex items-center justify-between gap-gutter-md">
      <div className="flex items-center gap-gutter-sm min-w-0">
        {backTo ? (
          <Link to={backTo} aria-label={backLabel} className={backClass}>
            <Icon name="arrow_back" className="text-title-lg" />
          </Link>
        ) : (
          <button type="button" onClick={() => navigate(-1)} aria-label={backLabel} className={backClass}>
            <Icon name="arrow_back" className="text-title-lg" />
          </button>
        )}
        <div className="min-w-0">
          <h1 className="font-headline text-title-md text-light-on-surface truncate">{title}</h1>
          {subtitle}
        </div>
      </div>
      {action}
    </header>
  );
}
