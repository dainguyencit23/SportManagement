import { useEffect, useState, type FormEvent } from 'react';
import { Link, useParams } from 'react-router-dom';
import { ownerFieldsApi } from '../../api/endpoints';
import type { FieldClosureResult, FieldResponse } from '../../api/types';
import { FormAlert, outlineButton } from '../../components/Form';
import Icon from '../../components/Icon';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { inputClass } from '../../components/OwnerParts';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { announceOwnerDataChanged } from '../../lib/owner';

/** Stitch screen "owner_close_field": move a field to Maintenance and start Smart Booking Recovery. */
export default function OwnerCloseFieldPage() {
  const { id = '' } = useParams();
  const [field, setField] = useState<FieldResponse | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [reason, setReason] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<FieldClosureResult | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    ownerFieldsApi
      .get(id, controller.signal)
      .then(setField)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setLoadError(e.message);
      });
    return () => controller.abort();
  }, [id]);

  async function submit(event: FormEvent) {
    event.preventDefault();
    const text = reason.trim();
    if (!text) return setError('Please enter a reason (1–500 characters).');
    setSubmitting(true);
    setError(null);
    try {
      setResult(await ownerFieldsApi.close(id, text));
      announceOwnerDataChanged();
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setSubmitting(false);
    }
  }

  const backTo = field ? `/owner/fields?center=${field.sportCenterId}` : '/owner/fields';

  return (
    <OwnerMain narrow>
      <OwnerHeader title={field ? `Close field — ${field.fieldName}` : 'Close field'} backTo={backTo} />
      {loadError && <ErrorState message={loadError} />}
      {!loadError && !field && <Skeleton className="h-64" />}

      {field && !result && field.status !== 'Active' && (
        <Card className="flex flex-col gap-gutter-md">
          <p className="font-body text-body-md text-light-on-surface">
            {field.fieldName} is <strong>{field.status}</strong>. Only an Active field can be closed.
          </p>
          <Link to={backTo} className={`${outlineButton} self-start`}>
            Back to fields
          </Link>
        </Card>
      )}

      {field && !result && field.status === 'Active' && (
        <Card className="p-gutter-xl">
          <form onSubmit={submit} className="flex flex-col gap-gutter-md">
            <div className="rounded bg-status-orange-bg text-status-orange-text p-gutter-md flex items-start gap-gutter-sm">
              <Icon name="warning" className="text-title-md shrink-0" />
              <p className="font-body text-body-md">
                Closing this field moves it to <strong>Maintenance</strong> and automatically sends a Smart Booking Recovery offer to every upcoming confirmed
                booking.
              </p>
            </div>
            {error && <FormAlert>{error}</FormAlert>}
            <label className="flex flex-col gap-1.5">
              <span className="font-label text-label-md text-light-on-surface">Reason (required, 1–500 characters) *</span>
              <textarea
                rows={3}
                maxLength={500}
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                placeholder="e.g., Floodlight circuit fault; electrician scheduled for tomorrow morning."
                className={`w-full ${inputClass}`}
              />
              <span className="self-end font-body text-body-sm text-light-on-surface-variant tabular-nums">{reason.length}/500</span>
            </label>
            <div className="flex flex-wrap items-center justify-end gap-gutter-sm">
              <Link to={backTo} className={outlineButton}>
                Cancel
              </Link>
              <button
                type="submit"
                disabled={submitting || !reason.trim()}
                className="px-gutter-lg py-2.5 rounded bg-light-error text-light-on-error font-label text-label-lg hover:opacity-95 disabled:opacity-60"
              >
                {submitting ? 'Closing…' : 'Close field & notify players'}
              </button>
            </div>
          </form>
        </Card>
      )}

      {result && field && (
        <>
          <FormAlert tone="success">{field.fieldName} is now in Maintenance. Reopen it from Field management when it is ready.</FormAlert>
          <Card className="flex flex-col gap-gutter-md">
            <h2 className="font-title text-title-lg text-light-on-surface">Closure result summary</h2>
            <div className="grid grid-cols-2 lg:grid-cols-4 gap-gutter-md">
              <Tile label="Affected bookings" value={result.affectedBookings} style="bg-light-surface-container-low text-light-on-surface" />
              <Tile label="With replacement options" value={result.optionsOffered} style="bg-status-green-bg text-status-green-text" />
              <Tile label="Cancelled & refunded" value={result.cancelledNoReplacement} style="bg-status-amber-bg text-status-amber-text" />
              <Tile label="Failed bookings" value={result.failed} style="bg-status-red-bg text-status-red-text" />
            </div>
            {result.failed > 0 && (
              <p className="font-body text-body-sm text-light-error">
                Some bookings could not be processed. Check them in Booking management and cancel or contact the players.
              </p>
            )}
            <div className="flex flex-wrap gap-gutter-sm">
              <Link to={backTo} className={outlineButton}>
                Back to fields
              </Link>
              <Link to={`/owner/bookings?field=${field.id}&center=${field.sportCenterId}`} className={outlineButton}>
                View bookings of this field
              </Link>
            </div>
          </Card>
        </>
      )}
    </OwnerMain>
  );
}

function Tile({ label, value, style }: { label: string; value: number; style: string }) {
  return (
    <div className={`p-gutter-md rounded ${style}`}>
      <div className="font-label text-label-sm">{label}</div>
      <div className="font-headline text-headline-lg tabular-nums">{value}</div>
    </div>
  );
}
