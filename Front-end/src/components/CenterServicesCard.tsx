import { useEffect, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { ownerServicesApi, type ServiceInput } from '../api/endpoints';
import type { FieldResponse, ServiceResponse } from '../api/types';
import { formatMoney } from '../lib/format';
import { FormAlert } from './Form';
import { StatusPill, inputClass, smallButton, smallDangerButton, smallPrimaryButton } from './OwnerParts';
import { Card, ErrorState, Skeleton } from './States';

type Notice = { tone: 'success' | 'error'; text: string } | null;

type FormValues = { serviceName: string; price: string; type: string; description: string; fieldIds: string[] };

function toInput(values: FormValues): ServiceInput {
  return {
    serviceName: values.serviceName.trim(),
    price: Number(values.price),
    type: values.type.trim() || null,
    description: values.description.trim() || null,
    fieldIds: values.fieldIds,
  };
}

/**
 * Owner: the add-on services of one sport center (create, edit, activate/deactivate, delete) and the fields that
 * offer each one. Shown on the center detail screen; field screens only tick which services they offer.
 */
export default function CenterServicesCard({ centerId, centerName, fields }: { centerId: string; centerName: string; fields: FieldResponse[] }) {
  const [services, setServices] = useState<ServiceResponse[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [editingId, setEditingId] = useState<string | 'new' | null>(null);
  const [notice, setNotice] = useState<Notice>(null);
  const bookableFields = fields.filter((f) => f.status !== 'Inactive');

  useEffect(() => {
    const controller = new AbortController();
    setError(null);
    ownerServicesApi
      .mine(centerId, controller.signal)
      .then(setServices)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [centerId, reloadKey]);

  // Opened from a field screen ("Manage … services"): bring this card into view once it has loaded.
  const loaded = services !== null;
  useEffect(() => {
    if (loaded && window.location.hash === '#services') document.getElementById('services')?.scrollIntoView({ block: 'start' });
  }, [loaded]);

  function upsert(saved: ServiceResponse) {
    setServices((prev) => {
      const list = prev ?? [];
      const next = list.some((s) => s.id === saved.id) ? list.map((s) => (s.id === saved.id ? saved : s)) : [...list, saved];
      return next.sort((a, b) => a.serviceName.localeCompare(b.serviceName));
    });
  }

  const fieldName = (fieldId: string) => fields.find((f) => f.id === fieldId)?.fieldName;

  return (
    <Card className="flex flex-col gap-gutter-md">
      <div className="flex flex-wrap items-start justify-between gap-gutter-sm">
        <div>
          <h2 className="font-title text-title-lg text-light-on-surface">Services</h2>
          <p className="font-body text-body-sm text-light-on-surface-variant">
            Add-ons players can order with a booking. Choose which fields sell each service; players only see the ones of the field they book.
          </p>
        </div>
        {editingId !== 'new' && (
          <button
            type="button"
            onClick={() => {
              setEditingId('new');
              setNotice(null);
            }}
            className={smallPrimaryButton}
          >
            + Add service
          </button>
        )}
      </div>

      {notice && <FormAlert tone={notice.tone}>{notice.text}</FormAlert>}

      {editingId === 'new' && (
        <ServiceForm
          title="New service"
          fields={bookableFields}
          initial={{ serviceName: '', price: '', type: '', description: '', fieldIds: bookableFields.map((f) => f.id) }}
          submitLabel="Add service"
          onCancel={() => setEditingId(null)}
          onSubmit={async (values) => {
            const created = await ownerServicesApi.create({ ...toInput(values), sportCenterId: centerId });
            upsert(created);
            setEditingId(null);
            setNotice({ tone: 'success', text: `${created.serviceName} was added to ${centerName}.` });
          }}
        />
      )}

      {error && <ErrorState message={error} onRetry={() => setReloadKey((k) => k + 1)} />}
      {!error && !services && [0, 1].map((i) => <Skeleton key={i} className="h-12" />)}
      {services && services.length === 0 && editingId !== 'new' && (
        <p className="font-body text-body-md text-light-on-surface-variant">{centerName} has no services yet.</p>
      )}

      {services && services.length > 0 && (
        <ul className="divide-y divide-light-outline-variant border-y border-light-outline-variant">
          {services.map((service) =>
            editingId === service.id ? (
              <li key={service.id} className="py-gutter-md">
                <ServiceForm
                  title={`Edit ${service.serviceName}`}
                  service={service}
                  fields={bookableFields}
                  initial={{
                    serviceName: service.serviceName,
                    price: String(service.price),
                    type: service.type ?? '',
                    description: service.description ?? '',
                    fieldIds: service.fieldIds.filter((fid) => bookableFields.some((f) => f.id === fid)),
                  }}
                  submitLabel="Save service"
                  onCancel={() => setEditingId(null)}
                  onSubmit={async (values) => {
                    upsert(await ownerServicesApi.update(service.id, toInput(values)));
                    setEditingId(null);
                    setNotice({ tone: 'success', text: `${values.serviceName.trim()} was updated.` });
                  }}
                  onStatus={async (active) => {
                    if (active) await ownerServicesApi.activate(service.id);
                    else await ownerServicesApi.deactivate(service.id);
                    upsert({ ...service, status: active ? 'Active' : 'Inactive' });
                    setEditingId(null);
                    setNotice({ tone: 'success', text: active ? `${service.serviceName} is on sale again.` : `${service.serviceName} is no longer sold.` });
                  }}
                  onDelete={async () => {
                    const { result } = await ownerServicesApi.remove(service.id);
                    if (result === 'Deleted') {
                      setServices((prev) => (prev ?? []).filter((s) => s.id !== service.id));
                      setNotice({ tone: 'success', text: `${service.serviceName} was deleted.` });
                    } else {
                      upsert({ ...service, status: 'Inactive' });
                      setNotice({ tone: 'success', text: `${service.serviceName} is already in bookings, so it was deactivated instead of deleted.` });
                    }
                    setEditingId(null);
                  }}
                />
              </li>
            ) : (
              <li key={service.id} className={`flex flex-wrap items-center gap-gutter-md py-3 ${service.status === 'Active' ? '' : 'opacity-70'}`}>
                <div className="flex-1 min-w-[200px]">
                  <div className="font-label text-label-lg text-light-on-surface">{service.serviceName}</div>
                  <div className="font-body text-body-sm text-light-on-surface-variant">
                    {[service.type, service.description].filter(Boolean).join(' · ') || '—'}
                  </div>
                </div>
                <div className="flex-1 min-w-[200px] flex flex-wrap gap-1">
                  {service.fieldIds.length === 0 ? (
                    <span className="font-body text-body-sm text-light-on-surface-variant italic">Not offered on any field</span>
                  ) : (
                    service.fieldIds.map((fid) =>
                      fieldName(fid) ? (
                        <span key={fid} className="px-2 py-0.5 rounded border border-light-outline-variant font-label text-label-sm text-light-on-surface">
                          {fieldName(fid)}
                        </span>
                      ) : null,
                    )
                  )}
                </div>
                <span className="font-headline text-title-md tabular-nums whitespace-nowrap">{formatMoney(service.price)}</span>
                <StatusPill status={service.status} />
                <button
                  type="button"
                  onClick={() => {
                    setEditingId(service.id);
                    setNotice(null);
                  }}
                  className={smallButton}
                >
                  Edit
                </button>
              </li>
            ),
          )}
        </ul>
      )}
    </Card>
  );
}

function ServiceForm({
  title,
  service,
  fields,
  initial,
  submitLabel,
  onCancel,
  onSubmit,
  onStatus,
  onDelete,
}: {
  title: string;
  service?: ServiceResponse;
  fields: FieldResponse[];
  initial: FormValues;
  submitLabel: string;
  onCancel: () => void;
  onSubmit: (values: FormValues) => Promise<void>;
  onStatus?: (active: boolean) => Promise<void>;
  onDelete?: () => Promise<void>;
}) {
  const [values, setValues] = useState<FormValues>(initial);
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [confirmDelete, setConfirmDelete] = useState(false);
  const set = (name: Exclude<keyof FormValues, 'fieldIds'>) => (e: { target: { value: string } }) => setValues((v) => ({ ...v, [name]: e.target.value }));

  function toggleField(fieldId: string) {
    setValues((v) => ({ ...v, fieldIds: v.fieldIds.includes(fieldId) ? v.fieldIds.filter((id) => id !== fieldId) : [...v.fieldIds, fieldId] }));
  }

  async function run(kind: string, action: () => Promise<void>) {
    setBusy(kind);
    setError(null);
    try {
      await action();
    } catch (e) {
      setError((e as Error).message);
      setBusy(null);
    }
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    run('save', () => onSubmit(values));
  }

  return (
    <form onSubmit={submit} className="flex flex-col gap-gutter-sm rounded border border-light-outline-variant bg-light-surface-container-low p-gutter-md">
      <div className="flex flex-wrap items-center justify-between gap-gutter-sm">
        <h3 className="font-headline text-title-lg uppercase">{title}</h3>
        {service && <StatusPill status={service.status} />}
      </div>
      <div className="grid gap-gutter-sm sm:grid-cols-2">
        <label className="flex flex-col gap-1 font-label text-label-md">
          Service name
          <input required maxLength={150} value={values.serviceName} onChange={set('serviceName')} className={inputClass} placeholder="Nước suối" />
        </label>
        <label className="flex flex-col gap-1 font-label text-label-md">
          Price (₫)
          <input required type="number" min={0} step={1000} value={values.price} onChange={set('price')} className={inputClass} placeholder="10000" />
        </label>
        <label className="flex flex-col gap-1 font-label text-label-md">
          Type
          <input maxLength={50} list="service-types" value={values.type} onChange={set('type')} className={inputClass} placeholder="Drink, Equipment…" />
          <datalist id="service-types">
            <option value="Drink" />
            <option value="Equipment" />
            <option value="Food" />
            <option value="Other" />
          </datalist>
        </label>
        <label className="flex flex-col gap-1 font-label text-label-md">
          Description
          <input value={values.description} onChange={set('description')} className={inputClass} placeholder="Optional" />
        </label>
      </div>

      <fieldset className="flex flex-col gap-1">
        <legend className="font-label text-label-md mb-1">Offered on fields</legend>
        {fields.length === 0 ? (
          <p className="font-body text-body-sm text-light-on-surface-variant">This center has no fields yet.</p>
        ) : (
          <div className="flex flex-wrap gap-x-gutter-md gap-y-1">
            {fields.map((f) => (
              <label key={f.id} className="flex items-center gap-2 font-body text-body-md cursor-pointer">
                <input type="checkbox" checked={values.fieldIds.includes(f.id)} onChange={() => toggleField(f.id)} className="w-4 h-4 accent-light-primary" />
                {f.fieldName}
                <span className="text-light-on-surface-variant text-body-sm">({f.fieldType})</span>
              </label>
            ))}
          </div>
        )}
      </fieldset>

      {service && service.fieldIds.length > 1 && (
        <p className="font-body text-body-sm text-status-amber-text bg-status-amber-bg rounded px-gutter-sm py-1.5">
          Name and price changes apply to every field that offers this service. Prices already in bookings do not change.
        </p>
      )}
      {error && <FormAlert>{error}</FormAlert>}

      {confirmDelete && onDelete ? (
        <div className="rounded bg-light-error-container p-gutter-md flex flex-wrap items-center gap-gutter-sm">
          <span className="flex-1 min-w-[200px] font-body text-body-md text-light-on-error-container">
            Delete {service?.serviceName}? It is removed from every field. If bookings already use it, it is deactivated instead.
          </span>
          <button type="button" onClick={() => setConfirmDelete(false)} className={smallButton}>
            Keep
          </button>
          <button type="button" disabled={!!busy} onClick={() => run('delete', onDelete)} className={`${smallDangerButton} bg-light-surface-container-lowest`}>
            {busy === 'delete' ? 'Deleting…' : 'Confirm delete'}
          </button>
        </div>
      ) : (
        <div className="flex flex-wrap gap-2">
          <button type="submit" disabled={!!busy} className={smallPrimaryButton}>
            {busy === 'save' ? 'Saving…' : submitLabel}
          </button>
          <button type="button" onClick={onCancel} className={smallButton}>
            Cancel
          </button>
          {service && onStatus && (
            <button type="button" disabled={!!busy} onClick={() => run('status', () => onStatus(service.status !== 'Active'))} className={smallButton}>
              {service.status === 'Active' ? 'Deactivate' : 'Activate'}
            </button>
          )}
          {onDelete && (
            <button type="button" onClick={() => setConfirmDelete(true)} className={`${smallDangerButton} ml-auto`}>
              Delete
            </button>
          )}
        </div>
      )}
    </form>
  );
}

/** Link to the center screen where services are managed. */
export function ManageServicesLink({ centerId, centerName }: { centerId: string; centerName: string }) {
  return (
    <Link to={`/owner/centers/${centerId}#services`} className="font-label text-label-md text-light-primary hover:underline">
      Manage {centerName} services
    </Link>
  );
}
