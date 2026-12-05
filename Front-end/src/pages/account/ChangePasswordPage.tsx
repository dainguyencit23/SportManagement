import { useState, type FormEvent } from 'react';
import { Link, Navigate, useNavigate } from 'react-router-dom';
import { authApi } from '../../api/endpoints';
import { useAuth } from '../../auth/AuthContext';
import ContextHeader from '../../components/ContextHeader';
import { FormAlert, TextField, outlineButton, passwordProblem, primaryButton } from '../../components/Form';

/** Stitch screen "change_password". */
export default function ChangePasswordPage() {
  const { isSignedIn } = useAuth();
  const navigate = useNavigate();
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [confirm, setConfirm] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [done, setDone] = useState(false);

  if (!isSignedIn) return <Navigate to="/sign-in?redirect=%2Faccount%2Fchange-password" replace />;

  const nextProblem = next ? passwordProblem(next) : null;
  const sameAsCurrent = next && current && next === current ? 'New password must be different from the current one.' : null;
  const mismatch = confirm && confirm !== next ? 'Passwords do not match.' : null;
  const canSubmit = !busy && current !== '' && passwordProblem(next) === null && !sameAsCurrent && confirm === next;

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!canSubmit) return;
    setBusy(true);
    setError(null);
    try {
      await authApi.changePassword(current, next, confirm);
      setDone(true);
      setCurrent('');
      setNext('');
      setConfirm('');
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="min-h-screen flex flex-col max-w-5xl mx-auto bg-light-surface">
      <ContextHeader title="Change password" backTo="/account" backLabel="Back to profile" />
      <main className="flex-1 px-page-margin pt-gutter-lg pb-12 flex flex-col gap-gutter-lg">
        <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-xl flex flex-col gap-gutter-md">
          {done ? (
            <>
              <FormAlert tone="success">Your password has been updated.</FormAlert>
              <Link to="/account" className={`w-full ${primaryButton}`}>
                Back to profile
              </Link>
            </>
          ) : (
            <form onSubmit={submit} className="flex flex-col gap-gutter-md" noValidate>
              <p className="font-body text-body-md text-light-on-surface-variant">
                Choose a strong password with at least 8 characters, including a letter and a digit.
              </p>
              {error && <FormAlert>{error}</FormAlert>}
              <TextField label="Current password" type="password" autoComplete="current-password" value={current} onChange={(e) => setCurrent(e.target.value)} />
              <TextField
                label="New password"
                type="password"
                autoComplete="new-password"
                value={next}
                onChange={(e) => setNext(e.target.value)}
                error={nextProblem ?? sameAsCurrent}
              />
              <TextField
                label="Confirm new password"
                type="password"
                autoComplete="new-password"
                value={confirm}
                onChange={(e) => setConfirm(e.target.value)}
                error={mismatch}
              />
              <div className="pt-gutter-sm flex items-center justify-end gap-gutter-sm">
                <button type="button" onClick={() => navigate('/account')} className={outlineButton}>
                  Cancel
                </button>
                <button type="submit" disabled={!canSubmit} className={primaryButton}>
                  {busy ? 'Updating…' : 'Update password'}
                </button>
              </div>
            </form>
          )}
        </section>
      </main>
    </div>
  );
}
