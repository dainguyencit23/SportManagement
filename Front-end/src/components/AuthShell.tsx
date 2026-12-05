import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import Icon from './Icon';

/** Centered auth layout from the Stitch "sign_up" and "forgot_password" screens. */
export default function AuthShell({
  icon = 'sports_soccer',
  title,
  subtitle,
  children,
  footer,
}: {
  icon?: string;
  title: string;
  subtitle?: ReactNode;
  children: ReactNode;
  footer?: ReactNode;
}) {
  return (
    <main className="min-h-screen flex flex-col items-center justify-center px-page-margin py-gutter-xl bg-light-surface">
      <div className="w-full max-w-md flex flex-col gap-gutter-lg">
        <div className="flex flex-col items-center text-center gap-gutter-sm">
          <Link to="/" aria-label="SportManagement home" className="inline-flex items-center justify-center w-12 h-12 rounded-md bg-light-primary text-light-on-primary shadow-sm">
            <Icon name={icon} className="text-headline-lg" />
          </Link>
          <h1 className="font-headline text-headline-lg text-light-on-surface">{title}</h1>
          {subtitle && <p className="font-body text-body-md text-light-on-surface-variant">{subtitle}</p>}
        </div>
        <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-xl flex flex-col gap-gutter-md">
          {children}
        </section>
        {footer && <div className="text-center font-body text-body-md text-light-on-surface-variant">{footer}</div>}
      </div>
    </main>
  );
}
