import { useCallback, useEffect, useState, type FormEvent, type ReactNode } from 'react';
import { adminServicesApi } from '../../api/endpoints';
import type { ServiceResponse } from '../../api/types';
import { FormAlert } from '../../components/Form';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { StatusPill, inputClass, smallButton, smallDangerButton, smallPrimaryButton } from '../../components/OwnerParts';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { formatMoney } from '../../lib/format';

const STATUSES = [
  { value: 'Active', label: 'Active' },
  { value: 'Inactive', label: 'Inactive' },
  { value: 'OutOfStock', label: 'Out of stock' },
];

const EMPTY = { serviceName: '', price: '', type: '', description: '' };

/** Stitch screen "admin_service_catalog": add-on services with create/edit form and status actions. */
export default function AdminServicesPage() {
  const [status, setStatus] = useState('');
  const [items, setItems] = useState<ServiceResponse[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [form, setForm] = useState(EMPTY);
  const [busy, setBusy] = useState<string | null>(null);
  const [notice, setNotice] = useState<{ tone: 'success' | 'error' | 'info'; text: string } | null>(null);
  const reload = useCallback(() => setReloadKey((k) => k + 1), []);

  useEffect(() => {
    const controller = new AbortController();
    setItems(null);
    setError(null);
    adminServicesApi
      .list({ status: status || undefined }, controller.signal)
      .then(setItems)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [status, reloadKey]);

  function edit(service: ServiceResponse) {
    setEditingId(service.id);
    setForm({ serviceName: service.serviceName, price: String(service.price), type: service.type ?? '', description: service.description ?? '' });
    setNotice(null);
  }

  function resetForm() {
    setEditingId(null);
    setForm(EMPTY);
  }

  async function run(key: string, action: () => Promise<unknown>, done: string) {
    setBusy(key);
    setNotice(null);
    try {
      await action();
      setNotice({ tone: 'success', text: done });
      reload();
    } catch (e) {
      setNotice({ tone: 'error', text: (e as Error).message });
    } finally {
      setBusy(null);
    }
  }

  async function save(event: FormEvent) {
    event.preventDefault();
    const price = Number(form.price);
    if (!form.serviceName.trim() || !Number.isFinite(price) || price < 0) {
      setNotice({ tone: 'error', text: 'Enter a service name and a price of 0 or more.' });
      return;
    }
    const body = { serviceName: form.serviceName.trim(), price, type: form.type.trim() || null, description: form.description.trim() || null };
    await run(
      'form',
      () => (editingId ? adminServicesApi.update(editingId, body) : adminServicesApi.create(body)),
      editingId ? 'Service updated.' : 'Service created.',
    );
    resetForm();
  }

  async function remove(service: ServiceResponse) {
    setBusy(service.id);
    setNotice(null);
    try {
      const { result } = await adminServicesApi.remove(service.id);
      setNotice(
        result === 'Deactivated'
          ? { tone: 'info', text: `${service.serviceName} has already been used in bookings, so it has been deactivated instead of permanently deleted.` }
          : { tone: 'success', text: `${service.serviceName} was deleted.` },
      );
      if (editingId === service.id) resetForm();
      reload();
    } catch (e) {
      setNotice({ tone: 'error', text: (e as Error).message });
    } finally {
      setBusy(null);
    }
  }

  return (
    <OwnerMain>
      <OwnerHeader title="Service catalog" subtitle="Manage add-on services available to players during booking." />
      {notice && <FormAlert tone={notice.tone === 'info' ? 'success' : notice.tone}>{notice.text}</FormAlert>}

      <div className="grid grid-cols-1 xl:grid-cols-3 gap-gutter-xl items-start">
        <Card className="xl:col-span-2 flex flex-col gap-gutter-md">
          <select aria-label="Filter by status" value={status} onChange={(e) => setStatus(e.target.value)} className={`self-start ${inputClass}`}>
            <option value="">All statuses</option>
            {STATUSES.map((s) => (
              <option key={s.value} value={s.value}>
                {s.label}
              </option>
            ))}
          </select>
          {error && <ErrorState message={error} onRetry={reload} />}
          {!error && !items && [0, 1, 2].map((i) => <Skeleton key={i} className="h-12" />)}
          {items && items.length === 0 && <p className="font-body text-body-md text-light-on-surface-variant py-gutter-md">No services.</p>}
          {items && items.length > 0 && (
            <div className="overflow-x-auto">
              <table className="w-full text-left border-collapse min-w-[640px] [&_th]:pr-3 [&_td]:pr-3">
                <thead>
                  <tr className="border-b border-light-outline-variant font-label text-label-md text-light-on-surface-variant">
                    <th className="py-2.5">Service</th>
                    <th className="py-2.5">Type</th>
                    <th className="py-2.5">Price</th>
                    <th className="py-2.5">Status</th>
                    <th className="py-2.5 text-right">Actions</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-light-outline-variant font-body text-body-md">
                  {items.map((service) => (
                    <tr key={service.id} className={service.id === editingId ? 'bg-light-surface-container-low' : ''}>
                      <td className="py-3">
                        <div className="font-label text-label-lg text-light-on-surface">{service.serviceName}</div>
                        {service.description && <div className="font-body text-body-sm text-light-on-surface-variant">{service.description}</div>}
                      </td>
                      <td className="py-3">{service.type || '—'}</td>
                      <td className="py-3 font-headline text-title-md tabular-nums whitespace-nowrap">{formatMoney(service.price)}</td>
                      <td className="py-3">
                        <StatusPill status={service.status} />
                      </td>
                      <td className="py-3">
                        <div className="flex justify-end gap-2">
                          <button type="button" onClick={() => edit(service)} className={smallButton}>
                            Edit
                          </button>
                          {service.status === 'Active' ? (
                            <button
                              type="button"
                              disabled={busy === service.id}
                              onClick={() => run(service.id, () => adminServicesApi.deactivate(service.id), `${service.serviceName} is no longer offered.`)}
                              className={smallButton}
                            >
                              Deactivate
                            </button>
                          ) : (
                            <button
                              type="button"
                              disabled={busy === service.id}
                              onClick={() => run(service.id, () => adminServicesApi.activate(service.id), `${service.serviceName} is offered again.`)}
                              className={smallButton}
                            >
                              Activate
                            </button>
                          )}
                          <button type="button" disabled={busy === service.id} onClick={() => remove(service)} className={smallDangerButton}>
                            Delete
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </Card>

        <Card className="flex flex-col gap-gutter-md">
          <div>
            <h2 className="font-title text-title-lg uppercase tracking-wider text-light-on-surface">{editingId ? 'Edit service' : 'Create service'}</h2>
            <p className="font-body text-body-sm text-light-on-surface-variant">Add a new catalog item or update the selected service.</p>
          </div>
          <form onSubmit={save} className="flex flex-col gap-gutter-md">
            <Field label="Service name">
              <input value={form.serviceName} maxLength={200} onChange={(e) => setForm({ ...form, serviceName: e.target.value })} className={inputClass} />
            </Field>
            <Field label="Price (₫)">
              <input
                type="number"
                min={0}
                step={1000}
                value={form.price}
                onChange={(e) => setForm({ ...form, price: e.target.value })}
                className={`tabular-nums ${inputClass}`}
              />
            </Field>
            <Field label="Type">
              <input value={form.type} list="service-types" onChange={(e) => setForm({ ...form, type: e.target.value })} className={inputClass} />
              <datalist id="service-types">
                <option value="Drink" />
                <option value="Equipment" />
                <option value="Apparel" />
              </datalist>
            </Field>
            <Field label="Description">
              <textarea
                rows={2}
                maxLength={500}
                value={form.description}
                onChange={(e) => setForm({ ...form, description: e.target.value })}
                className={inputClass}
              />
            </Field>
            <div className="flex gap-gutter-sm">
              <button type="submit" disabled={busy === 'form'} className={`${smallPrimaryButton} px-gutter-lg py-2`}>
                {busy === 'form' ? 'Saving…' : 'Save service'}
              </button>
              <button type="button" onClick={resetForm} className={`${smallButton} px-gutter-lg py-2`}>
                {editingId ? 'Cancel edit' : 'Reset'}
              </button>
            </div>
          </form>
        </Card>
      </div>
    </OwnerMain>
  );
}

function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <label className="flex flex-col gap-1.5">
      <span className="font-label text-label-md text-light-on-surface">{label}</span>
      {children}
    </label>
  );
}
