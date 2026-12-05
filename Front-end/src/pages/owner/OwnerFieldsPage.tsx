import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { ownerFieldsApi } from '../../api/endpoints';
import type { FieldResponse } from '../../api/types';
import { FormAlert } from '../../components/Form';
import Icon from '../../components/Icon';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { StatusPill, inputClass, smallButton, smallDangerButton, smallPrimaryButton } from '../../components/OwnerParts';
import { Card, EmptyState, ErrorState, Skeleton } from '../../components/States';
import { formatMoney } from '../../lib/format';
import { announceOwnerDataChanged, useOwnerCenters } from '../../lib/owner';
import { SPORTS } from '../../lib/sports';

/** Stitch screen "owner_field_management": fields of one center, add/edit/close/reopen/delete. */
export default function OwnerFieldsPage() {
  const { centers, error: centersError, reload: reloadCenters } = useOwnerCenters();
  const [searchParams, setSearchParams] = useSearchParams();
  const centerId = searchParams.get('center') ?? centers?.[0]?.id ?? '';

  const [fields, setFields] = useState<FieldResponse[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [confirmDeleteId, setConfirmDeleteId] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [actionError, setActionError] = useState<{
    fieldId: string;
    message: string;
  } | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const reload = useCallback(() => setReloadKey((k) => k + 1), []);

  useEffect(() => {
    if (!centerId) return;
    const controller = new AbortController();
    setFields(null);
    setError(null);
    ownerFieldsApi
      .mine(centerId, controller.signal)
      .then(setFields)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [centerId, reloadKey]);

  function selectCenter(id: string) {
    setSearchParams({ center: id }, { replace: true });
    setEditingId(null);
    setConfirmDeleteId(null);
    setActionError(null);
    setNotice(null);
  }

  async function run(field: FieldResponse, action: () => Promise<unknown>, done: string) {
    setBusyId(field.id);
    setActionError(null);
    setNotice(null);
    try {
      await action();
      setNotice(done);
      setConfirmDeleteId(null);
      announceOwnerDataChanged();
      reload();
    } catch (e) {
      setActionError({ fieldId: field.id, message: (e as Error).message });
      setConfirmDeleteId(null);
    } finally {
      setBusyId(null);
    }
  }

  // Deleted fields are Inactive in the API; they stay listed at the bottom, without actions.
  const sorted = fields ? [...fields].sort((a, b) => Number(a.status === 'Inactive') - Number(b.status === 'Inactive')) : null;

  return (
    <OwnerMain>
      <OwnerHeader
        title="Field management"
        subtitle="Select a sport center to manage its fields and pricing."
        actions={
          centers &&
          centers.length > 0 && (
            <label className="flex items-center gap-gutter-sm">
              <span className="font-label text-label-md text-light-on-surface">Center</span>
              <select value={centerId} onChange={(e) => selectCenter(e.target.value)} className={`w-72 max-w-full ${inputClass}`}>
                {centers.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.centerName}
                  </option>
                ))}
              </select>
            </label>
          )
        }
      />

      {centersError && <ErrorState message={centersError} onRetry={reloadCenters} />}
      {centers && centers.length === 0 && (
        <EmptyState
          icon="stadium"
          title="No sport centers yet"
          message="Create a center first, then add its fields."
          action={{ label: 'Create center', to: '/owner/centers/new' }}
        />
      )}
      {notice && <FormAlert tone="success">{notice}</FormAlert>}

      {centerId && (
        <>
          <Card>
            {error && <ErrorState message={error} onRetry={reload} />}
            {!error && !sorted && [0, 1, 2].map((i) => <Skeleton key={i} className="h-12 mb-2" />)}
            {sorted && sorted.length === 0 && (
              <p className="font-body text-body-md text-light-on-surface-variant py-gutter-md">This center has no fields yet. Add one below.</p>
            )}
            {sorted && sorted.length > 0 && (
              <div className="overflow-x-auto">
                <table className="w-full text-left border-collapse min-w-[640px] [&_th]:pr-3 [&_td]:pr-3">
                  <thead>
                    <tr className="border-b border-light-surface-variant font-label text-label-md text-light-on-surface-variant">
                      <th className="py-2.5">Field name</th>
                      <th className="py-2.5">Type</th>
                      <th className="py-2.5">Price / hr</th>
                      <th className="py-2.5">Status</th>
                      <th className="py-2.5 text-right">Actions</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-light-surface-container-low font-body text-body-md">
                    {sorted.map((field) =>
                      editingId === field.id ? (
                        <tr key={field.id}>
                          <td colSpan={5} className="py-3">
                            <FieldForm
                              initial={field}
                              submitLabel="Save"
                              onCancel={() => setEditingId(null)}
                              onSubmit={async (values) => {
                                await ownerFieldsApi.update(field.id, values);
                                setEditingId(null);
                                setNotice(`${values.fieldName} saved.`);
                                reload();
                              }}
                            />
                          </td>
                        </tr>
                      ) : (
                        <FieldRow
                          key={field.id}
                          field={field}
                          busy={busyId === field.id}
                          confirmingDelete={confirmDeleteId === field.id}
                          error={actionError?.fieldId === field.id ? actionError.message : null}
                          onEdit={() => {
                            setEditingId(field.id);
                            setActionError(null);
                          }}
                          onReopen={() => run(field, () => ownerFieldsApi.reactivate(field.id), `${field.fieldName} is Active again.`)}
                          onAskDelete={() => {
                            setConfirmDeleteId(field.id);
                            setActionError(null);
                          }}
                          onCancelDelete={() => setConfirmDeleteId(null)}
                          onDelete={() => run(field, () => ownerFieldsApi.remove(field.id), `${field.fieldName} was removed.`)}
                        />
                      ),
                    )}
                  </tbody>
                </table>
              </div>
            )}
          </Card>

          <Card className="flex flex-col gap-gutter-md">
            <h2 className="font-title text-title-lg text-light-on-surface">Add new field</h2>
            <FieldForm
              key={centerId}
              submitLabel="Add field"
              onSubmit={async (values) => {
                await ownerFieldsApi.create({
                  sportCenterId: centerId,
                  ...values,
                });
                setNotice(`${values.fieldName} added.`);
                announceOwnerDataChanged();
                reload();
              }}
            />
          </Card>
        </>
      )}
    </OwnerMain>
  );
}

function FieldRow({
  field,
  busy,
  confirmingDelete,
  error,
  onEdit,
  onReopen,
  onAskDelete,
  onCancelDelete,
  onDelete,
}: {
  field: FieldResponse;
  busy: boolean;
  confirmingDelete: boolean;
  error: string | null;
  onEdit: () => void;
  onReopen: () => void;
  onAskDelete: () => void;
  onCancelDelete: () => void;
  onDelete: () => void;
}) {
  const removed = field.status === 'Inactive';
  // The API refuses to delete a field with upcoming confirmed bookings; offer closing instead.
  const blocked = !!error && /upcoming Confirmed bookings/i.test(error);
  return (
    <>
      <tr className={removed ? 'opacity-60' : ''}>
        <td className="py-3 font-label text-label-lg">
          {removed ? (
            field.fieldName
          ) : (
            <Link to={`/owner/fields/${field.id}/services`} className="hover:text-light-primary hover:underline">
              {field.fieldName}
            </Link>
          )}
        </td>
        <td className="py-3">{field.fieldType}</td>
        <td className="py-3 tabular-nums">{formatMoney(field.pricePerSlot)}</td>
        <td className="py-3">
          <StatusPill status={removed ? 'Removed' : field.status} />
        </td>
        <td className="py-3">
          {removed ? (
            <span className="block text-right font-body text-body-sm text-light-on-surface-variant">Removed fields cannot be booked</span>
          ) : confirmingDelete ? (
            <div className="flex flex-wrap justify-end items-center gap-2">
              <span className="font-label text-label-sm text-light-error">Remove {field.fieldName}?</span>
              <button type="button" onClick={onCancelDelete} className={smallButton}>
                Keep
              </button>
              <button type="button" disabled={busy} onClick={onDelete} className={`${smallDangerButton} bg-light-error-container`}>
                {busy ? 'Removing…' : 'Remove'}
              </button>
            </div>
          ) : (
            <div className="flex flex-wrap justify-end gap-2">
              <button type="button" onClick={onEdit} className={smallButton}>
                Edit
              </button>
              <Link to={`/owner/fields/${field.id}/services`} className={smallButton}>
                <Icon name="local_drink" className="text-[16px]" />
                Services
              </Link>
              {field.status === 'Active' && (
                <Link
                  to={`/owner/fields/${field.id}/close`}
                  className="inline-flex items-center px-2.5 py-1 rounded border border-status-orange-text text-status-orange-text font-label text-label-sm hover:bg-status-orange-bg"
                >
                  Close field
                </Link>
              )}
              {field.status === 'Maintenance' && (
                <button type="button" disabled={busy} onClick={onReopen} className={smallPrimaryButton}>
                  {busy ? 'Reopening…' : 'Reopen'}
                </button>
              )}
              <button type="button" onClick={onAskDelete} className={smallDangerButton}>
                Delete
              </button>
            </div>
          )}
        </td>
      </tr>
      {error && (
        <tr>
          <td colSpan={5} className="pb-3">
            {blocked ? (
              <div
                role="alert"
                className="rounded-md bg-light-error-container text-light-on-error-container p-gutter-md flex flex-wrap items-center gap-gutter-md"
              >
                <Icon name="block" className="text-title-lg shrink-0" />
                <div className="flex-1 min-w-[240px]">
                  <div className="font-title text-title-md">Deleting this field is blocked</div>
                  <div className="font-body text-body-md">
                    {field.fieldName} has upcoming confirmed bookings. Close the field to Maintenance instead so players receive recovery offers or refunds.
                  </div>
                </div>
                {field.status === 'Active' && (
                  <Link
                    to={`/owner/fields/${field.id}/close`}
                    className="px-gutter-md py-2 rounded bg-light-error text-light-on-error font-label text-label-md"
                  >
                    Close field instead
                  </Link>
                )}
              </div>
            ) : (
              <FormAlert>{error}</FormAlert>
            )}
          </td>
        </tr>
      )}
    </>
  );
}

type FieldValues = {
  fieldName: string;
  fieldType: string;
  pricePerSlot: number;
};

/** Add / edit form: name, type, hourly price (> 0). */
function FieldForm({
  initial,
  submitLabel,
  onSubmit,
  onCancel,
}: {
  initial?: FieldResponse;
  submitLabel: string;
  onSubmit: (values: FieldValues) => Promise<void>;
  onCancel?: () => void;
}) {
  const [fieldName, setFieldName] = useState(initial?.fieldName ?? '');
  const [fieldType, setFieldType] = useState(initial?.fieldType ?? SPORTS[0].value);
  const [price, setPrice] = useState(initial ? String(initial.pricePerSlot) : '300000');
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // Keep a legacy type (not in the sport list) selectable when editing.
  const types: string[] = SPORTS.map((s) => s.value);
  if (initial && !types.includes(initial.fieldType)) types.push(initial.fieldType);

  async function submit(event: FormEvent) {
    event.preventDefault();
    const value = Number(price);
    if (!fieldName.trim()) return setError('Field name is required.');
    if (!Number.isFinite(value) || value <= 0) return setError('Price per hour must be greater than 0.');
    setSaving(true);
    setError(null);
    try {
      await onSubmit({
        fieldName: fieldName.trim(),
        fieldType,
        pricePerSlot: value,
      });
      if (!initial) {
        setFieldName('');
      }
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setSaving(false);
    }
  }

  return (
    <form onSubmit={submit} noValidate className="flex flex-col gap-gutter-sm">
      {error && <FormAlert>{error}</FormAlert>}
      <div className="grid grid-cols-1 md:grid-cols-4 gap-gutter-md items-end">
        <label className="flex flex-col gap-1.5">
          <span className="font-label text-label-md text-light-on-surface">Field name *</span>
          <input
            type="text"
            value={fieldName}
            maxLength={100}
            onChange={(e) => setFieldName(e.target.value)}
            placeholder="e.g., Pitch A2"
            className={inputClass}
          />
        </label>
        <label className="flex flex-col gap-1.5">
          <span className="font-label text-label-md text-light-on-surface">Field type *</span>
          <select value={fieldType} onChange={(e) => setFieldType(e.target.value)} className={inputClass}>
            {types.map((t) => (
              <option key={t} value={t}>
                {t}
              </option>
            ))}
          </select>
        </label>
        <label className="flex flex-col gap-1.5">
          <span className="font-label text-label-md text-light-on-surface">Price / hour (₫ &gt; 0) *</span>
          <input type="number" min={1000} step={1000} value={price} onChange={(e) => setPrice(e.target.value)} className={`${inputClass} tabular-nums`} />
        </label>
        <div className="flex gap-gutter-sm">
          {onCancel && (
            <button
              type="button"
              onClick={onCancel}
              className="flex-1 px-gutter-lg py-2.5 rounded border border-light-outline-variant bg-light-surface-container-lowest font-label text-label-lg"
            >
              Cancel
            </button>
          )}
          <button
            type="submit"
            disabled={saving}
            className="flex-1 px-gutter-lg py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:opacity-95 disabled:opacity-60"
          >
            {saving ? 'Saving…' : submitLabel}
          </button>
        </div>
      </div>
    </form>
  );
}
