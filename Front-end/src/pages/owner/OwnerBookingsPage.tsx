import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { bookingsApi, ownerBookingsApi, ownerFieldsApi } from '../../api/endpoints';
import { BookingStatus, type BookingDetail, type FieldResponse, type OwnerBookingRow, type PagedResult } from '../../api/types';
import { BookingStatusChip, SlotChip, SummaryRow } from '../../components/BookingParts';
import { FormAlert } from '../../components/Form';
import Icon from '../../components/Icon';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { ReasonForm, SelectField, inputClass, smallButton, smallDangerButton, smallPrimaryButton } from '../../components/OwnerParts';
import Pagination from '../../components/Pagination';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { bookingReference, formatDate, formatMoney } from '../../lib/format';
import { announceOwnerDataChanged, ownerSlotRange, useOwnerCenters } from '../../lib/owner';
import { sortedSlots } from '../../lib/useBookingView';

const STATUS_OPTIONS = [
  [BookingStatus.Pending, 'Pending'],
  [BookingStatus.Confirmed, 'Confirmed'],
  [BookingStatus.RecoveryRequired, 'Recovery required'],
  [BookingStatus.Completed, 'Completed'],
  [BookingStatus.Cancelled, 'Cancelled'],
  [BookingStatus.Expired, 'Expired'],
  [BookingStatus.NoShow, 'No-show'],
] as const;

const PAGE_SIZE = 20;

/** Stitch screen "owner_booking_management": filters, booking list and a detail panel with owner actions. */
export default function OwnerBookingsPage() {
  const { centers } = useOwnerCenters();
  const [params, setParams] = useSearchParams();
  const centerId = params.get('center') ?? '';
  const fieldId = params.get('field') ?? '';
  const date = params.get('date') ?? '';
  const status = params.get('status') ?? '';
  const page = Number(params.get('page') ?? '1') || 1;
  const selectedId = params.get('booking');

  const [fields, setFields] = useState<FieldResponse[]>([]);
  const [result, setResult] = useState<PagedResult<OwnerBookingRow> | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const reload = useCallback(() => setReloadKey((k) => k + 1), []);

  function update(changes: Record<string, string | null>, resetPage = true) {
    const next = new URLSearchParams(params);
    Object.entries(changes).forEach(([key, value]) => (value ? next.set(key, value) : next.delete(key)));
    if (resetPage) next.delete('page');
    setParams(next, { replace: true });
  }

  useEffect(() => {
    if (!centerId) {
      setFields([]);
      return;
    }
    const controller = new AbortController();
    ownerFieldsApi
      .mine(centerId, controller.signal)
      .then(setFields)
      .catch(() => setFields([]));
    return () => controller.abort();
  }, [centerId]);

  useEffect(() => {
    const controller = new AbortController();
    setResult(null);
    setError(null);
    ownerBookingsApi
      .list(
        {
          sportCenterId: centerId || undefined,
          fieldId: fieldId || undefined,
          date: date || undefined,
          status: status ? Number(status) : undefined,
          pageNumber: page,
          pageSize: PAGE_SIZE,
        },
        controller.signal,
      )
      .then(setResult)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [centerId, fieldId, date, status, page, reloadKey]);

  const selectedRow = result?.items.find((b) => b.id === selectedId) ?? null;
  const hasFilters = !!(centerId || fieldId || date || status);

  return (
    <OwnerMain>
      <OwnerHeader
        title="Booking management"
        actions={
          <Link
            to="/owner/check-in"
            className="inline-flex items-center gap-gutter-sm px-gutter-lg py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:opacity-95"
          >
            <Icon name="qr_code_scanner" className="text-title-md" />
            Quick check-in
          </Link>
        }
      />

      <Card className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-5 gap-gutter-md items-end">
        <SelectField label="Center" value={centerId} onChange={(v) => update({ center: v, field: null })}>
          <option value="">All centers</option>
          {centers?.map((c) => (
            <option key={c.id} value={c.id}>
              {c.centerName}
            </option>
          ))}
        </SelectField>
        <SelectField label="Field" value={fieldId} onChange={(v) => update({ field: v })}>
          <option value="">{centerId ? 'All fields' : 'Pick a center first'}</option>
          {fields.map((f) => (
            <option key={f.id} value={f.id}>
              {f.fieldName}
            </option>
          ))}
        </SelectField>
        <label className="flex flex-col gap-1.5">
          <span className="font-label text-label-md text-light-on-surface">Date</span>
          <input type="date" value={date} onChange={(e) => update({ date: e.target.value })} className={`${inputClass} tabular-nums`} />
        </label>
        <SelectField label="Status" value={status} onChange={(v) => update({ status: v })}>
          <option value="">All statuses</option>
          {STATUS_OPTIONS.map(([value, label]) => (
            <option key={value} value={value}>
              {label}
            </option>
          ))}
        </SelectField>
        <button
          type="button"
          disabled={!hasFilters}
          onClick={() => update({ center: null, field: null, date: null, status: null })}
          className="px-gutter-md py-2 rounded border border-light-outline-variant bg-light-surface-container-lowest font-label text-label-md text-light-on-surface hover:bg-light-surface-container-low disabled:opacity-50"
        >
          Clear filters
        </button>
      </Card>

      <div className="grid grid-cols-1 lg:grid-cols-5 gap-gutter-lg items-start">
        <section className="lg:col-span-3 flex flex-col gap-gutter-sm">
          {error && <ErrorState message={error} onRetry={reload} />}
          {!error && !result && [0, 1, 2, 3].map((i) => <Skeleton key={i} className="h-16" />)}
          {result && result.items.length === 0 && (
            <Card>
              <p className="font-body text-body-md text-light-on-surface-variant">No bookings match these filters.</p>
            </Card>
          )}
          {result?.items.map((b) => {
            const active = b.id === selectedId;
            return (
              <button
                key={b.id}
                type="button"
                aria-pressed={active}
                onClick={() => update({ booking: b.id }, false)}
                className={`text-left rounded-md p-gutter-md flex items-center justify-between gap-gutter-md transition-colors duration-state-change ${
                  active
                    ? 'border-2 border-light-primary bg-light-primary-container/40'
                    : 'border border-light-surface-variant bg-light-surface-container-lowest hover:border-light-primary'
                }`}
              >
                <div className="min-w-0">
                  <div className="font-label text-label-lg text-light-on-surface truncate">
                    {bookingReference(b.id)} · {b.playerName ?? 'Player'}
                  </div>
                  <div className="font-body text-body-sm text-light-on-surface-variant tabular-nums">
                    {b.fieldName} · {b.bookingDate ? formatDate(b.bookingDate) : '—'} · {ownerSlotRange(b.bookingSlots)} · {formatMoney(b.totalPrice)}
                  </div>
                  {!centerId && <div className="font-body text-body-sm text-light-on-surface-variant truncate">{b.sportCenterName}</div>}
                </div>
                <BookingStatusChip status={b.status} />
              </button>
            );
          })}
          {result && result.totalPages > 1 && <Pagination page={page} totalPages={result.totalPages} onChange={(p) => update({ page: String(p) }, false)} />}
        </section>

        <aside className="lg:col-span-2 lg:sticky lg:top-gutter-lg">
          {selectedId ? (
            <BookingPanel
              key={selectedId}
              bookingId={selectedId}
              row={selectedRow}
              onChanged={() => {
                announceOwnerDataChanged();
                reload();
              }}
              onClose={() => update({ booking: null }, false)}
            />
          ) : (
            <Card className="flex flex-col items-center text-center gap-gutter-sm py-gutter-xl">
              <Icon name="touch_app" className="text-headline-lg text-light-on-surface-variant" />
              <p className="font-body text-body-md text-light-on-surface-variant">Select a booking to see its details and actions.</p>
            </Card>
          )}
        </aside>
      </div>
    </OwnerMain>
  );
}

type Mode = 'idle' | 'reject' | 'cancel' | 'issue';

function BookingPanel({ bookingId, row, onChanged, onClose }: { bookingId: string; row: OwnerBookingRow | null; onChanged: () => void; onClose: () => void }) {
  const [detail, setDetail] = useState<BookingDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [mode, setMode] = useState<Mode>('idle');
  const [busy, setBusy] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [code, setCode] = useState('');

  useEffect(() => {
    const controller = new AbortController();
    setError(null);
    bookingsApi
      .get(bookingId, controller.signal)
      .then(setDetail)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [bookingId, reloadKey]);

  async function act<T>(action: () => Promise<T>, done: string | ((value: T) => string)) {
    setBusy(true);
    setActionError(null);
    setNotice(null);
    try {
      const value = await action();
      setNotice(typeof done === 'function' ? done(value) : done);
      setMode('idle');
      setReloadKey((k) => k + 1);
      onChanged();
    } catch (e) {
      setActionError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  async function checkIn(event: FormEvent) {
    event.preventDefault();
    const typed = code.trim().toUpperCase();
    if (!typed) return;
    setBusy(true);
    setActionError(null);
    setNotice(null);
    try {
      await ownerBookingsApi.checkIn(bookingId, typed);
      setNotice('Check-in code verified. The player can start playing.');
      setCode('');
    } catch (e) {
      setActionError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  if (error) return <ErrorState message={error} />;
  if (!detail) return <Skeleton className="h-96" />;

  const status = detail.status;
  const slots = sortedSlots(detail);

  return (
    <Card className="flex flex-col gap-gutter-md">
      <div className="flex items-center justify-between gap-gutter-sm">
        <h2 className="font-title text-title-md text-light-on-surface">Booking {bookingReference(detail.id)}</h2>
        <div className="flex items-center gap-1">
          <BookingStatusChip status={status} />
          <button
            type="button"
            aria-label="Close details"
            onClick={onClose}
            className="inline-flex items-center justify-center w-8 h-8 rounded-full hover:bg-light-surface-container-low"
          >
            <Icon name="close" className="text-title-md" />
          </button>
        </div>
      </div>

      {row && (
        <div className="font-body text-body-sm text-light-on-surface-variant">
          Player: {row.playerName ?? 'Unknown'}
          {row.playerPhone ? ` (${row.playerPhone})` : ''}
        </div>
      )}

      <div className="flex flex-col gap-2">
        {row && <SummaryRow label="Field">{`${row.fieldName} · ${row.sportCenterName}`}</SummaryRow>}
        <SummaryRow label="Date">{detail.bookingDate ? formatDate(detail.bookingDate) : '—'}</SummaryRow>
        <div className="flex flex-wrap gap-2">
          {slots.map((s) => (
            <SlotChip key={s.id}>{`${s.startTime?.slice(0, 5)} – ${s.endTime?.slice(0, 5)}`}</SlotChip>
          ))}
        </div>
        {detail.bookingServices.map((s) => (
          <SummaryRow key={s.id} label={`${s.serviceName} × ${s.quantity}`}>
            {formatMoney(s.price * s.quantity)}
          </SummaryRow>
        ))}
        <SummaryRow label="Total">{formatMoney(detail.totalPrice)}</SummaryRow>
        <SummaryRow label="Paid">
          {detail.payments.some((p) => p.status === 3)
            ? formatMoney(detail.payments.filter((p) => p.status === 3).reduce((s, p) => s + p.amount, 0))
            : 'Not paid'}
        </SummaryRow>
        {detail.cancellationReason && <p className="font-body text-body-sm text-light-on-surface-variant">Reason: {detail.cancellationReason}</p>}
      </div>

      {notice && <FormAlert tone="success">{notice}</FormAlert>}
      {actionError && <FormAlert>{actionError}</FormAlert>}

      {status === BookingStatus.Pending && mode === 'idle' && (
        <div className="grid grid-cols-2 gap-2">
          <button
            type="button"
            disabled={busy}
            onClick={() => act(() => ownerBookingsApi.confirm(bookingId), 'Booking confirmed.')}
            className={`${smallPrimaryButton} py-2`}
          >
            Confirm
          </button>
          <button type="button" onClick={() => setMode('reject')} className={`${smallDangerButton} py-2`}>
            Reject
          </button>
        </div>
      )}
      {mode === 'reject' && (
        <ReasonForm
          label="Reason for rejecting"
          submitLabel="Reject booking"
          danger
          busy={busy}
          onCancel={() => setMode('idle')}
          onSubmit={(reason) => act(() => ownerBookingsApi.reject(bookingId, reason), 'Booking rejected.')}
        />
      )}

      {status === BookingStatus.Confirmed && mode === 'idle' && (
        <div className="flex flex-col gap-2">
          <form onSubmit={checkIn} className="flex gap-2">
            <input
              type="text"
              aria-label="Check-in code"
              value={code}
              onChange={(e) => setCode(e.target.value)}
              placeholder="Enter check-in code"
              className={`flex-1 min-w-0 ${inputClass} py-1.5 font-mono text-body-sm uppercase`}
            />
            <button type="submit" disabled={busy || !code.trim()} className={`${smallPrimaryButton} px-3 py-1.5`}>
              Check in
            </button>
          </form>
          <div className="grid grid-cols-3 gap-2">
            <button
              type="button"
              disabled={busy}
              onClick={() => act(() => ownerBookingsApi.complete(bookingId), 'Booking marked as completed.')}
              className={`${smallButton} py-1.5`}
            >
              Complete
            </button>
            <button
              type="button"
              disabled={busy}
              onClick={() => act(() => ownerBookingsApi.noShow(bookingId), 'Booking marked as no-show.')}
              className={`${smallButton} py-1.5`}
            >
              No-show
            </button>
            <button type="button" onClick={() => setMode('cancel')} className={`${smallDangerButton} py-1.5`}>
              Cancel
            </button>
          </div>
          <div className="pt-gutter-sm border-t border-light-surface-variant flex flex-col gap-2">
            <div className="font-label text-label-md text-status-orange-text">Report issue – create replacement options</div>
            <button
              type="button"
              onClick={() => setMode('issue')}
              className="px-gutter-md py-2 rounded bg-status-orange-bg text-status-orange-text font-label text-label-md hover:opacity-90"
            >
              Generate replacement options
            </button>
          </div>
        </div>
      )}
      {mode === 'cancel' && (
        <ReasonForm
          label="Reason for cancelling (the player is refunded in full)"
          submitLabel="Cancel booking"
          danger
          busy={busy}
          onCancel={() => setMode('idle')}
          onSubmit={(reason) => act(() => ownerBookingsApi.cancel(bookingId, reason), 'Booking cancelled. A full refund was started.')}
        />
      )}
      {mode === 'issue' && (
        <IssueForm
          busy={busy}
          onCancel={() => setMode('idle')}
          onSubmit={(reason, description) =>
            act(
              () => ownerBookingsApi.createRecovery(bookingId, reason, description),
              (offer) =>
                offer.options.length > 0
                  ? `${offer.options.length} replacement option${offer.options.length === 1 ? ' was' : 's were'} sent to the player.`
                  : 'No replacement was available; the player was notified.',
            )
          }
        />
      )}

      {status === BookingStatus.RecoveryRequired && (
        <p className="font-body text-body-sm text-light-on-surface-variant">
          Waiting for the player to choose a replacement or reject the offer. The offer ends when the first slot starts.
        </p>
      )}
      {status === BookingStatus.Completed && (
        <p className="font-body text-body-sm text-light-on-surface-variant">The match is completed. The player can now leave a review.</p>
      )}
    </Card>
  );
}

function IssueForm({ busy, onSubmit, onCancel }: { busy: boolean; onSubmit: (reason: string, description: string) => void; onCancel: () => void }) {
  const [reason, setReason] = useState('');
  const [description, setDescription] = useState('');
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault();
        if (reason.trim()) onSubmit(reason.trim(), description.trim());
      }}
      className="flex flex-col gap-2 rounded bg-light-surface-container-low p-gutter-md"
    >
      <input
        type="text"
        aria-label="Issue reason"
        value={reason}
        maxLength={500}
        autoFocus
        onChange={(e) => setReason(e.target.value)}
        placeholder="Reason (e.g., Turf damage)"
        className={`${inputClass} py-1.5 text-body-sm`}
      />
      <textarea
        rows={2}
        aria-label="Issue description"
        value={description}
        maxLength={500}
        onChange={(e) => setDescription(e.target.value)}
        placeholder="Description (optional)…"
        className={`${inputClass} py-1.5 text-body-sm`}
      />
      <div className="flex justify-end gap-2">
        <button type="button" onClick={onCancel} className={smallButton}>
          Back
        </button>
        <button
          type="submit"
          disabled={busy || !reason.trim()}
          className="px-gutter-md py-1.5 rounded bg-status-orange-bg text-status-orange-text font-label text-label-sm disabled:opacity-60"
        >
          {busy ? 'Generating…' : 'Send replacement options'}
        </button>
      </div>
    </form>
  );
}
