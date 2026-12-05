import { useEffect, useState, type FormEvent, type ReactNode } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { adminCentersApi, adminUsersApi, usersApi, type UserStatusName } from '../../api/endpoints';
import type { UserResponse } from '../../api/types';
import Avatar from '../../components/Avatar';
import { FormAlert } from '../../components/Form';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { StatusPill, inputClass, smallButton, smallDangerButton, smallPrimaryButton } from '../../components/OwnerParts';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { announceAdminDataChanged } from '../../lib/admin';
import { formatDate, parseUtc } from '../../lib/format';

const STATUS_CHOICES: UserStatusName[] = ['Active', 'Inactive', 'Suspended', 'Rejected'];

/** Stitch screen "admin_user_detail": profile, status change with reason, and account deletion. */
export default function AdminUserDetailPage() {
  const { id = '' } = useParams();
  const navigate = useNavigate();
  const [myId, setMyId] = useState<string | null>(null);
  const [user, setUser] = useState<UserResponse | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [centerCount, setCenterCount] = useState<number | null>(null);
  const [status, setStatus] = useState<UserStatusName>('Active');
  const [reason, setReason] = useState('');
  const [busy, setBusy] = useState(false);
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [notice, setNotice] = useState<{ tone: 'success' | 'error'; text: string } | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setError(null);
    adminUsersApi
      .get(id, controller.signal)
      .then((u) => {
        setUser(u);
        if (STATUS_CHOICES.includes(u.status as UserStatusName)) setStatus(u.status as UserStatusName);
      })
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [id, reloadKey]);

  // ASSUMPTION: There is no "centers by owner" API, so the count comes from the admin center list (first 100 centers).
  useEffect(() => {
    if (!user?.roles.includes('Owner')) return;
    const controller = new AbortController();
    adminCentersApi
      .search({ pageSize: 100 }, controller.signal)
      .then((page) => setCenterCount(page.items.filter((c) => c.ownerId === user.id).length))
      .catch(() => setCenterCount(null));
    return () => controller.abort();
  }, [user]);

  // The session keeps no user id, so read it once to stop admins changing their own account.
  useEffect(() => {
    usersApi
      .me()
      .then((u) => setMyId(u.id))
      .catch(() => setMyId(null));
  }, []);

  const isSelf = myId === id;

  async function saveStatus(event: FormEvent) {
    event.preventDefault();
    if (!user) return;
    setBusy(true);
    setNotice(null);
    try {
      await adminUsersApi.setStatus(user.id, status, reason.trim());
      setNotice({ tone: 'success', text: `Status changed to ${status}.` });
      setReason('');
      announceAdminDataChanged();
      setReloadKey((k) => k + 1);
    } catch (e) {
      setNotice({ tone: 'error', text: (e as Error).message });
    } finally {
      setBusy(false);
    }
  }

  async function deleteAccount() {
    if (!user) return;
    setBusy(true);
    setNotice(null);
    try {
      await adminUsersApi.remove(user.id);
      announceAdminDataChanged();
      navigate('/admin', { replace: true });
    } catch (e) {
      setNotice({ tone: 'error', text: (e as Error).message });
      setConfirmDelete(false);
      setBusy(false);
    }
  }

  const created = parseUtc(user?.createdAt);

  return (
    <OwnerMain narrow>
      <OwnerHeader title="User detail" backTo="/admin" />
      {notice && <FormAlert tone={notice.tone}>{notice.text}</FormAlert>}
      {error && <ErrorState message={error} onRetry={() => setReloadKey((k) => k + 1)} />}
      {!error && !user && <Skeleton className="h-64" />}

      {user && (
        <>
          <Card className="flex flex-col gap-gutter-lg">
            <div className="flex flex-wrap items-center gap-gutter-md">
              <Avatar name={user.name} url={user.avatarUrl} className="w-16 h-16 text-title-lg" />
              <div className="min-w-0 flex-1">
                <div className="flex flex-wrap items-center gap-gutter-sm">
                  <h2 className="font-headline text-headline-md text-light-on-surface">{user.name}</h2>
                  <StatusPill status={user.status} />
                </div>
                <div className="font-body text-body-sm text-light-on-surface-variant tabular-nums">
                  {user.roles.join(', ')} · Member since {created ? formatDate(created) : '—'}
                </div>
              </div>
              <span className="font-mono text-mono-md text-light-on-surface-variant">#USR-{user.id.slice(0, 4).toUpperCase()}</span>
            </div>
            <dl className="grid grid-cols-1 sm:grid-cols-2 gap-gutter-md">
              <Info label="Email address">{user.email}</Info>
              <Info label="Phone number">{user.phoneNumber || 'Not added'}</Info>
              <Info label="Assigned role">{user.roles.join(', ')}</Info>
              {user.roles.includes('Owner') && (
                <Info label="Owned sport centers">{centerCount === null ? '…' : `${centerCount} center${centerCount === 1 ? '' : 's'}`}</Info>
              )}
            </dl>
          </Card>

          <Card className="flex flex-col gap-gutter-md">
            <div>
              <h2 className="font-title text-title-lg uppercase tracking-wider text-light-on-surface">Change status</h2>
              <p className="font-body text-body-md text-light-on-surface-variant">Update account status and optionally record a reason.</p>
            </div>
            {isSelf ? (
              <p className="font-body text-body-md text-light-on-surface-variant">You cannot change the status of your own account.</p>
            ) : (
              <form onSubmit={saveStatus} className="flex flex-col gap-gutter-md">
                <label className="flex flex-col gap-1.5">
                  <span className="font-label text-label-md text-light-on-surface">New status</span>
                  <select value={status} onChange={(e) => setStatus(e.target.value as UserStatusName)} className={inputClass}>
                    {STATUS_CHOICES.map((s) => (
                      <option key={s} value={s}>
                        {s}
                      </option>
                    ))}
                  </select>
                </label>
                <label className="flex flex-col gap-1.5">
                  <span className="font-label text-label-md text-light-on-surface">Reason (optional)</span>
                  <textarea rows={2} maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} className={inputClass} />
                </label>
                <button type="submit" disabled={busy || status === user.status} className={`${smallPrimaryButton} self-start px-gutter-lg py-2`}>
                  {busy ? 'Saving…' : 'Save status change'}
                </button>
              </form>
            )}
          </Card>

          {!isSelf && user.status !== 'Deleted' && (
            <Card className="flex flex-col gap-gutter-md border-light-error">
              <div>
                <h2 className="font-title text-title-lg uppercase tracking-wider text-light-error">Delete account</h2>
                <p className="font-body text-body-md text-light-on-surface-variant">Mark this account as Deleted. This cannot be undone.</p>
              </div>
              {!confirmDelete ? (
                <button type="button" onClick={() => setConfirmDelete(true)} className={`${smallDangerButton} self-start px-gutter-lg py-2`}>
                  Delete account
                </button>
              ) : (
                <div className="rounded bg-light-error-container p-gutter-md flex flex-col gap-gutter-sm">
                  <p className="font-label text-label-lg text-light-on-error-container">Confirm account deletion?</p>
                  <p className="font-body text-body-md text-light-on-error-container">{user.name} will lose access to SportManagement immediately.</p>
                  <div className="flex gap-2">
                    <button type="button" onClick={() => setConfirmDelete(false)} className={smallButton}>
                      Cancel
                    </button>
                    <button type="button" disabled={busy} onClick={deleteAccount} className={`${smallDangerButton} bg-light-surface-container-lowest`}>
                      {busy ? 'Deleting…' : 'Confirm delete'}
                    </button>
                  </div>
                </div>
              )}
            </Card>
          )}
        </>
      )}
    </OwnerMain>
  );
}

function Info({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-0.5">
      <dt className="font-label text-label-sm uppercase tracking-wider text-light-on-surface-variant">{label}</dt>
      <dd className="font-body text-body-md text-light-on-surface break-words">{children}</dd>
    </div>
  );
}
