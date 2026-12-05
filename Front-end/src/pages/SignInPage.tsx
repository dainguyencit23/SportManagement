import { useState, type FormEvent } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import Icon from '../components/Icon';

// TEMPORARY: a minimal sign-in so the Favorites screen can be used. Replace it with the
// "Sign in" design from Stitch Prompt 1 when that design is exported.
export default function SignInPage() {
  const { signIn } = useAuth();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const redirect = safeRedirect(searchParams.get('redirect'));
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await signIn(email.trim(), password);
      navigate(redirect, { replace: true });
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  const inputClass =
    'w-full rounded border border-light-outline-variant bg-light-surface-container-lowest px-gutter-md py-2.5 font-body text-body-md text-light-on-surface focus:border-light-primary focus:ring-1 focus:ring-light-primary';

  return (
    <div className="min-h-screen flex items-center justify-center px-page-margin bg-light-surface">
      <form
        onSubmit={handleSubmit}
        className="w-full max-w-sm bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-xl flex flex-col gap-gutter-lg"
      >
        <Link to="/" className="flex items-center gap-gutter-sm self-center">
          <span className="inline-flex items-center justify-center w-9 h-9 rounded bg-light-primary text-light-on-primary">
            <Icon name="sports_soccer" className="text-title-lg" />
          </span>
          <span className="font-headline text-title-md text-light-on-surface">SportManagement</span>
        </Link>
        <h1 className="font-headline text-headline-md text-light-on-surface text-center">Sign in</h1>

        {error && (
          <p role="alert" className="rounded bg-light-error-container text-light-on-error-container px-gutter-md py-2 font-body text-body-md">
            {error}
          </p>
        )}

        <label className="flex flex-col gap-1.5">
          <span className="font-label text-label-md text-light-on-surface">Email</span>
          <input type="email" required autoComplete="email" value={email} onChange={(e) => setEmail(e.target.value)} className={inputClass} />
        </label>
        <label className="flex flex-col gap-1.5">
          <span className="font-label text-label-md text-light-on-surface">Password</span>
          <input
            type="password"
            required
            autoComplete="current-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            className={inputClass}
          />
        </label>
        <button
          type="submit"
          disabled={busy}
          className="inline-flex items-center justify-center px-gutter-lg py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:opacity-95 disabled:opacity-60"
        >
          {busy ? 'Signing in…' : 'Sign in'}
        </button>
      </form>
    </div>
  );
}

/** Only same-app paths are allowed, so a crafted link cannot send the user to another site. */
function safeRedirect(value: string | null) {
  return value && value.startsWith('/') && !value.startsWith('//') ? value : '/';
}
