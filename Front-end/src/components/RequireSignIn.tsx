import type { ReactNode } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { EmptyState } from './States';

/** Shows a sign-in prompt instead of the page when no one is signed in. */
export default function RequireSignIn({ title, message, children }: { title: string; message: string; children: ReactNode }) {
  const { isSignedIn } = useAuth();
  const location = useLocation();
  if (isSignedIn) return <>{children}</>;
  const redirect = encodeURIComponent(location.pathname + location.search);
  return (
    <main className="flex-1 px-page-margin pt-gutter-lg pb-24 flex flex-col gap-gutter-lg">
      <EmptyState icon="lock" title={title} message={message} action={{ label: 'Sign in', to: `/sign-in?redirect=${redirect}` }} />
      <p className="text-center font-body text-body-md text-light-on-surface-variant">
        No account yet?{' '}
        <Link to="/sign-up" className="font-label text-label-lg text-light-primary hover:underline">
          Create one
        </Link>
      </p>
    </main>
  );
}
