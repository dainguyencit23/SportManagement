import { useState, type FormEvent } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { ApiError } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { PENDING_APPROVAL_MESSAGE, readPendingOwner, savePendingOwner } from '../../auth/pendingOwner';
import AuthShell from '../../components/AuthShell';
import { FormAlert, TextField, primaryButton } from '../../components/Form';
import { isAdmin, isOwner } from '../../lib/owner';
import { safeRedirect } from '../../lib/redirect';

// ASSUMPTION: Stitch has no "Sign in" screen in this batch, so this page reuses the sign_up layout.
export default function SignInPage() {
  const { signIn } = useAuth();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const redirect = safeRedirect(searchParams.get('redirect'));
  const [email, setEmail] = useState(searchParams.get('email') ?? '');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const notice = searchParams.get('reset') === '1' ? 'Password updated. Sign in with your new password.' : null;

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    const trimmed = email.trim();
    try {
      const signedIn = await signIn(trimmed, password);
      // Owners land in the Owner Portal unless they came from a specific page.
      navigate(redirect !== '/' ? redirect : isAdmin(signedIn) ? '/admin' : isOwner(signedIn) ? '/owner' : '/', { replace: true });
    } catch (e) {
      if (e instanceof ApiError && e.status === 401 && e.message === PENDING_APPROVAL_MESSAGE) {
        const known = readPendingOwner();
        savePendingOwner(known && known.email.toLowerCase() === trimmed.toLowerCase() ? known : { email: trimmed });
        navigate('/awaiting-approval', { replace: true });
        return;
      }
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <AuthShell
      title="Welcome back"
      subtitle="Sign in to book fields and manage your account."
      footer={
        <>
          New to SportManagement?{' '}
          <Link to="/sign-up" className="font-label text-label-lg text-light-primary hover:underline">
            Create an account
          </Link>
        </>
      }
    >
      <form onSubmit={handleSubmit} className="flex flex-col gap-gutter-md" noValidate>
        {notice && !error && <FormAlert tone="success">{notice}</FormAlert>}
        {error && <FormAlert>{error}</FormAlert>}
        <TextField
          label="Email"
          type="email"
          required
          autoComplete="email"
          placeholder="you@example.com"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
        />
        <TextField
          label="Password"
          type="password"
          required
          autoComplete="current-password"
          placeholder="Enter your password"
          value={password}
          onChange={(e) => setPassword(e.target.value)}
        />
        <Link to="/forgot-password" className="self-end -mt-1 font-label text-label-md text-light-primary hover:underline">
          Forgot password?
        </Link>
        <button type="submit" disabled={busy || !email.trim() || !password} className={`w-full ${primaryButton}`}>
          {busy ? 'Signing in…' : 'Sign in'}
        </button>
      </form>
    </AuthShell>
  );
}
