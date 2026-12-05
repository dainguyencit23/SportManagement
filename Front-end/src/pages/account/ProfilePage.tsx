import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { usersApi } from '../../api/endpoints';
import type { UserResponse } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { isAdmin, isOwner } from '../../lib/owner';
import Avatar from '../../components/Avatar';
import { FormAlert, TextField, outlineButton, primaryButton } from '../../components/Form';
import Icon from '../../components/Icon';
import RequireSignIn from '../../components/RequireSignIn';
import { ErrorState, Skeleton } from '../../components/States';
import { formatDate } from '../../lib/format';

const ROLE_CHIP: Record<string, string> = {
  Player: 'bg-status-green-bg text-status-green-text',
  Owner: 'bg-status-blue-bg text-status-blue-text',
  Admin: 'bg-status-amber-bg text-status-amber-text',
};

/** Stitch screen "my_profile". */
export default function ProfilePage() {
  return (
    <RequireSignIn title="Sign in to see your profile" message="Your profile, password and sign-out options are here once you sign in.">
      <Profile />
    </RequireSignIn>
  );
}

function Profile() {
  const { user: sessionUser, signOut, updateName } = useAuth();
  // Holds belong to players; an owner-only account has none.
  const showHolds = !sessionUser || sessionUser.roles.includes('Player') || (!isOwner(sessionUser) && !isAdmin(sessionUser));
  const navigate = useNavigate();
  const [user, setUser] = useState<UserResponse | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [editing, setEditing] = useState(false);
  const [name, setName] = useState('');
  const [phone, setPhone] = useState('');
  const [avatarUrl, setAvatarUrl] = useState('');
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);

  const load = useCallback((signal?: AbortSignal) => {
    setLoadError(null);
    usersApi
      .me(signal)
      .then(setUser)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setLoadError(e.message);
      });
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    load(controller.signal);
    return () => controller.abort();
  }, [load]);

  function startEdit() {
    if (!user) return;
    setName(user.name);
    setPhone(user.phoneNumber ?? '');
    setAvatarUrl(user.avatarUrl ?? '');
    setSaveError(null);
    setSaved(false);
    setEditing(true);
  }

  async function save(event: FormEvent) {
    event.preventDefault();
    if (!name.trim()) {
      setSaveError('Enter your full name.');
      return;
    }
    setSaving(true);
    setSaveError(null);
    try {
      // An empty string clears the phone number or avatar on the backend.
      const next = await usersApi.updateMe({
        name: name.trim(),
        phoneNumber: phone.trim(),
        avatarUrl: avatarUrl.trim(),
      });
      setUser(next);
      updateName(next.name);
      setEditing(false);
      setSaved(true);
    } catch (e) {
      setSaveError((e as Error).message);
    } finally {
      setSaving(false);
    }
  }

  function handleSignOut() {
    signOut();
    navigate('/', { replace: true });
  }

  const shown = editing ? { name: name || user?.name || '', avatar: avatarUrl } : { name: user?.name ?? '', avatar: user?.avatarUrl };

  return (
    <main className="flex-1 px-page-margin pt-gutter-lg pb-24 flex flex-col gap-gutter-lg">
      <div className="flex items-center justify-between gap-gutter-md">
        <h1 className="font-headline text-headline-lg text-light-on-surface">My profile</h1>
        {user && !editing && (
          <button
            type="button"
            onClick={startEdit}
            className="inline-flex items-center gap-1.5 px-gutter-md py-2 rounded bg-light-surface-container-lowest border border-light-outline-variant text-light-on-surface font-label text-label-md hover:bg-light-surface-container-low"
          >
            <Icon name="edit" className="text-body-md" />
            Edit profile
          </button>
        )}
      </div>

      {loadError && <ErrorState message={loadError} onRetry={() => load()} />}
      {!loadError && !user && <Skeleton className="h-96" />}

      {user && (
        <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-xl flex flex-col gap-gutter-lg">
          <div className="flex items-center gap-gutter-lg">
            <Avatar name={shown.name} url={shown.avatar} />
            <div className="flex flex-col gap-1 min-w-0">
              <div className="flex items-center gap-gutter-sm flex-wrap">
                <h2 className="font-title text-title-lg text-light-on-surface break-words">{shown.name}</h2>
                {user.roles.map((role) => (
                  <span
                    key={role}
                    className={`inline-flex items-center px-2.5 py-0.5 rounded-full font-label text-label-sm ${ROLE_CHIP[role] ?? 'bg-light-surface-container text-light-on-surface'}`}
                  >
                    {role}
                  </span>
                ))}
              </div>
              <p className="font-body text-body-sm text-light-on-surface-variant tabular-nums">Member since {formatDate(user.createdAt)}</p>
            </div>
          </div>

          {saved && !editing && <FormAlert tone="success">Your profile has been updated.</FormAlert>}

          <form onSubmit={save} className="flex flex-col gap-gutter-md" noValidate>
            {saveError && <FormAlert>{saveError}</FormAlert>}
            {editing && (
              <TextField
                label="Avatar image URL"
                type="url"
                placeholder="https://…"
                maxLength={2048}
                value={avatarUrl}
                onChange={(e) => setAvatarUrl(e.target.value)}
                hint="Leave empty to use your initials."
              />
            )}
            <TextField
              label="Full name"
              autoComplete="name"
              maxLength={255}
              readOnly={!editing}
              value={editing ? name : user.name}
              onChange={(e) => setName(e.target.value)}
            />
            <TextField label="Email (read-only)" type="email" readOnly value={user.email} className="cursor-not-allowed" />
            <TextField
              label="Phone number"
              type="tel"
              inputMode="numeric"
              autoComplete="tel"
              placeholder={editing ? '09xx xxx xxx' : 'Not added'}
              readOnly={!editing}
              className="tabular-nums"
              value={editing ? phone : (user.phoneNumber ?? '')}
              onChange={(e) => setPhone(e.target.value)}
            />
            {editing && (
              <div className="pt-gutter-sm flex items-center justify-end gap-gutter-sm">
                <button type="button" onClick={() => setEditing(false)} disabled={saving} className={outlineButton}>
                  Cancel
                </button>
                <button type="submit" disabled={saving} className={primaryButton}>
                  {saving ? 'Saving…' : 'Save changes'}
                </button>
              </div>
            )}
          </form>
        </section>
      )}

      <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm divide-y divide-light-surface-container-low">
        {showHolds && (
          <Link to="/holds" className="p-gutter-lg flex items-center justify-between hover:bg-light-surface-container-low transition-colors">
            <div className="flex items-center gap-gutter-md">
              <Icon name="timer" className="text-title-lg text-light-primary" />
              <div>
                <div className="font-label text-label-lg text-light-on-surface">My active holds</div>
                <div className="font-body text-body-sm text-light-on-surface-variant">Slots held while you finish booking</div>
              </div>
            </div>
            <Icon name="chevron_right" className="text-title-md text-light-on-surface-variant" />
          </Link>
        )}
        <Link to="/account/change-password" className="p-gutter-lg flex items-center justify-between hover:bg-light-surface-container-low transition-colors">
          <div className="flex items-center gap-gutter-md">
            <Icon name="lock" className="text-title-lg text-light-primary" />
            <div>
              <div className="font-label text-label-lg text-light-on-surface">Change password</div>
              <div className="font-body text-body-sm text-light-on-surface-variant">Update your current password</div>
            </div>
          </div>
          <Icon name="chevron_right" className="text-title-md text-light-on-surface-variant" />
        </Link>
        <button
          type="button"
          onClick={handleSignOut}
          className="w-full p-gutter-lg flex items-center justify-between hover:bg-light-error-container transition-colors"
        >
          <div className="flex items-center gap-gutter-md">
            <Icon name="logout" className="text-title-lg text-light-error" />
            <span className="font-label text-label-lg text-light-error">Sign out</span>
          </div>
          <Icon name="chevron_right" className="text-title-md text-light-on-surface-variant" />
        </button>
      </section>
    </main>
  );
}
