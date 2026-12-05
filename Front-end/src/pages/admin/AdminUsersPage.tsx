import { useCallback, useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { adminUsersApi, type UserStatusName } from '../../api/endpoints';
import type { PagedResult, UserResponse } from '../../api/types';
import Avatar from '../../components/Avatar';
import { FormAlert } from '../../components/Form';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { ReasonForm, StatusPill, inputClass, smallButton, smallDangerButton, smallPrimaryButton } from '../../components/OwnerParts';
import Pagination from '../../components/Pagination';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { announceAdminDataChanged } from '../../lib/admin';
import { formatDate, parseUtc } from '../../lib/format';

const STATUSES: UserStatusName[] = ['Active', 'Pending', 'Inactive', 'Suspended', 'Rejected', 'Deleted'];

/** Stitch screen "admin_user_management": search users and approve or reject pending owner applications. */
export default function AdminUsersPage() {
  const [params, setParams] = useSearchParams();
  const role = params.get('role') ?? '';
  const status = (params.get('status') ?? '') as UserStatusName | '';
  const [keywordInput, setKeywordInput] = useState(params.get('q') ?? '');
  const [page, setPage] = useState(1);
  const [data, setData] = useState<PagedResult<UserResponse> | null>(null);
  const [pending, setPending] = useState<PagedResult<UserResponse> | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [rejectingId, setRejectingId] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [notice, setNotice] = useState<{ tone: 'success' | 'error'; text: string } | null>(null);
  const keyword = params.get('q') ?? '';

  const reload = useCallback(() => setReloadKey((k) => k + 1), []);

  function setFilter(name: string, value: string) {
    const next = new URLSearchParams(params);
    if (value) next.set(name, value);
    else next.delete(name);
    setParams(next, { replace: true });
    setPage(1);
  }

  // Search after typing stops.
  useEffect(() => {
    const timer = window.setTimeout(() => {
      if (keywordInput.trim() !== keyword) setFilter('q', keywordInput.trim());
    }, 350);
    return () => window.clearTimeout(timer);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [keywordInput]);

  useEffect(() => {
    const controller = new AbortController();
    setData(null);
    setError(null);
    adminUsersApi
      .search({ keyword: keyword || undefined, role: role || undefined, status: status || undefined, pageNumber: page, pageSize: 10 }, controller.signal)
      .then(setData)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [keyword, role, status, page, reloadKey]);

  useEffect(() => {
    const controller = new AbortController();
    adminUsersApi
      .search({ status: 'Pending', role: 'Owner', pageSize: 20 }, controller.signal)
      .then(setPending)
      .catch(() => undefined);
    return () => controller.abort();
  }, [reloadKey]);

  async function decide(user: UserResponse, next: UserStatusName, reason?: string) {
    setBusyId(user.id);
    setNotice(null);
    try {
      await adminUsersApi.setStatus(user.id, next, reason);
      setNotice({
        tone: 'success',
        text: next === 'Active' ? `${user.name} is approved and can now create sport centers.` : `${user.name}'s application was rejected.`,
      });
      setRejectingId(null);
      announceAdminDataChanged();
      reload();
    } catch (e) {
      setNotice({ tone: 'error', text: (e as Error).message });
    } finally {
      setBusyId(null);
    }
  }

  const pendingCount = pending?.totalCount ?? 0;

  return (
    <OwnerMain>
      <OwnerHeader title="User management" subtitle="Search accounts, manage statuses, and review pending owner applications." />

      {notice && <FormAlert tone={notice.tone}>{notice.text}</FormAlert>}

      {pendingCount > 0 && (
        <a href="#pending-owners" className="rounded-md bg-status-amber-bg text-status-amber-text px-gutter-lg py-3 font-label text-label-lg self-start">
          {pendingCount} owner{pendingCount === 1 ? '' : 's'} awaiting approval
        </a>
      )}

      <Card className="flex flex-col gap-gutter-md">
        <div className="flex flex-wrap gap-gutter-sm">
          <input
            type="search"
            aria-label="Search users"
            value={keywordInput}
            onChange={(e) => setKeywordInput(e.target.value)}
            placeholder="Search by name, email or phone..."
            className={`flex-1 min-w-[220px] ${inputClass}`}
          />
          <select aria-label="Filter by role" value={role} onChange={(e) => setFilter('role', e.target.value)} className={inputClass}>
            <option value="">All roles</option>
            <option value="Admin">Admin</option>
            <option value="Owner">Owner</option>
            <option value="Player">Player</option>
          </select>
          <select aria-label="Filter by status" value={status} onChange={(e) => setFilter('status', e.target.value)} className={inputClass}>
            <option value="">All statuses</option>
            {STATUSES.map((s) => (
              <option key={s} value={s}>
                {s}
              </option>
            ))}
          </select>
        </div>

        {error && <ErrorState message={error} onRetry={reload} />}
        {!error && !data && [0, 1, 2].map((i) => <Skeleton key={i} className="h-12" />)}
        {data && data.items.length === 0 && <p className="font-body text-body-md text-light-on-surface-variant py-gutter-md">No users match these filters.</p>}
        {data && data.items.length > 0 && (
          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse min-w-[760px] [&_th]:pr-3 [&_td]:pr-3">
              <thead>
                <tr className="border-b border-light-outline-variant font-label text-label-md text-light-on-surface-variant">
                  <th className="py-2.5">User</th>
                  <th className="py-2.5">Phone</th>
                  <th className="py-2.5">Roles</th>
                  <th className="py-2.5">Status</th>
                  <th className="py-2.5">Created</th>
                  <th className="py-2.5 text-right">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-light-outline-variant font-body text-body-md">
                {data.items.map((user) => {
                  const created = parseUtc(user.createdAt);
                  const pendingOwner = user.status === 'Pending' && user.roles.includes('Owner');
                  return (
                    <tr key={user.id}>
                      <td className="py-3">
                        <div className="flex items-center gap-gutter-sm min-w-0">
                          <Avatar name={user.name} url={user.avatarUrl} className="w-9 h-9 text-label-md" />
                          <div className="min-w-0">
                            <div className="font-label text-label-lg text-light-on-surface truncate">{user.name}</div>
                            <div className="font-body text-body-sm text-light-on-surface-variant truncate">{user.email}</div>
                          </div>
                        </div>
                      </td>
                      <td className="py-3 tabular-nums whitespace-nowrap">{user.phoneNumber || '—'}</td>
                      <td className="py-3">{user.roles.join(', ')}</td>
                      <td className="py-3">
                        <StatusPill status={user.status} />
                      </td>
                      <td className="py-3 tabular-nums whitespace-nowrap">{created ? formatDate(created) : '—'}</td>
                      <td className="py-3">
                        <div className="flex justify-end gap-2">
                          {pendingOwner ? (
                            <>
                              <button type="button" disabled={busyId === user.id} onClick={() => decide(user, 'Active')} className={smallPrimaryButton}>
                                Approve
                              </button>
                              <button
                                type="button"
                                disabled={busyId === user.id}
                                onClick={() => {
                                  // The reason form lives in the "awaiting approval" list below.
                                  setRejectingId(user.id);
                                  document.getElementById('pending-owners')?.scrollIntoView({ behavior: 'smooth' });
                                }}
                                className={smallDangerButton}
                              >
                                Reject
                              </button>
                            </>
                          ) : (
                            <Link to={`/admin/users/${user.id}`} className={smallButton}>
                              View detail
                            </Link>
                          )}
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
        {data && (
          <div className="flex flex-wrap items-center justify-between gap-gutter-sm">
            <span className="font-body text-body-sm text-light-on-surface-variant tabular-nums">
              {data.totalCount} user{data.totalCount === 1 ? '' : 's'}
            </span>
            <Pagination page={page} totalPages={data.totalPages} onChange={setPage} />
          </div>
        )}
      </Card>

      <section id="pending-owners" className="flex flex-col gap-gutter-md">
        <div>
          <h2 className="font-title text-title-lg uppercase tracking-wider text-light-on-surface">Owner accounts awaiting approval</h2>
          <p className="font-body text-body-md text-light-on-surface-variant">
            Approve verified facility owners so they can create sport centers and accept bookings.
          </p>
        </div>
        <Card>
          {!pending && <Skeleton className="h-12" />}
          {pending && pending.items.length === 0 && <p className="font-body text-body-md text-light-on-surface-variant">No owner applications are waiting.</p>}
          {pending && pending.items.length > 0 && (
            <ul className="divide-y divide-light-outline-variant">
              {pending.items.map((user) => {
                const requested = parseUtc(user.createdAt);
                return (
                  <li key={user.id} className="py-3 flex flex-col gap-gutter-sm">
                    <div className="flex flex-wrap items-center justify-between gap-gutter-md">
                      <div className="min-w-0">
                        <div className="font-label text-label-lg text-light-on-surface">{user.name}</div>
                        <div className="font-body text-body-sm text-light-on-surface-variant tabular-nums">
                          {[user.email, user.phoneNumber, requested ? `Requested ${formatDate(requested)}` : null].filter(Boolean).join(' · ')}
                        </div>
                      </div>
                      <div className="flex gap-2">
                        <button type="button" disabled={busyId === user.id} onClick={() => decide(user, 'Active')} className={smallPrimaryButton}>
                          Approve
                        </button>
                        <button type="button" disabled={busyId === user.id} onClick={() => setRejectingId(user.id)} className={smallDangerButton}>
                          Reject
                        </button>
                      </div>
                    </div>
                    {rejectingId === user.id && (
                      <ReasonForm
                        label={`Why are you rejecting ${user.name}'s owner application?`}
                        submitLabel="Reject application"
                        danger
                        busy={busyId === user.id}
                        onCancel={() => setRejectingId(null)}
                        onSubmit={(reason) => decide(user, 'Rejected', reason)}
                      />
                    )}
                  </li>
                );
              })}
            </ul>
          )}
        </Card>
      </section>
    </OwnerMain>
  );
}
