import { useEffect, useMemo, useState } from 'react';
import { useParams } from 'react-router-dom';
import { ownerCentersApi, ownerFieldsApi, ownerServicesApi } from '../../api/endpoints';
import type { FieldResponse, ServiceResponse } from '../../api/types';
import { ManageServicesLink } from '../../components/CenterServicesCard';
import { FormAlert, ctaButton } from '../../components/Form';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { StatusPill } from '../../components/OwnerParts';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { formatMoney } from '../../lib/format';

/**
 * Which add-on services one field offers. The services belong to the field's sport center and are created and
 * edited on the center screen; here the owner only ticks the ones players can order when booking this field.
 */
export default function OwnerFieldServicesPage() {
  const { id = '' } = useParams();
  const [field, setField] = useState<FieldResponse | null>(null);
  const [centerName, setCenterName] = useState('');
  const [services, setServices] = useState<ServiceResponse[] | null>(null);
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [saving, setSaving] = useState(false);
  const [notice, setNotice] = useState<{ tone: 'success' | 'error'; text: string } | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setError(null);
    (async () => {
      try {
        const loaded = await ownerFieldsApi.get(id, controller.signal);
        const [center, list] = await Promise.all([
          ownerCentersApi.get(loaded.sportCenterId, controller.signal),
          ownerServicesApi.mine(loaded.sportCenterId, controller.signal),
        ]);
        setField(loaded);
        setCenterName(center.centerName);
        setServices(list);
        setSelected(new Set(list.filter((s) => s.fieldIds.includes(loaded.id)).map((s) => s.id)));
      } catch (e) {
        if ((e as Error).name !== 'AbortError') setError((e as Error).message);
      }
    })();
    return () => controller.abort();
  }, [id, reloadKey]);

  const saved = useMemo(() => new Set((services ?? []).filter((s) => s.fieldIds.includes(id)).map((s) => s.id)), [services, id]);
  const dirty = saved.size !== selected.size || [...selected].some((sid) => !saved.has(sid));

  function toggle(serviceId: string) {
    setSelected((prev) => {
      const next = new Set(prev);
      if (next.has(serviceId)) next.delete(serviceId);
      else next.add(serviceId);
      return next;
    });
  }

  async function save() {
    setSaving(true);
    setNotice(null);
    try {
      await ownerServicesApi.setForField(id, [...selected]);
      setServices((prev) =>
        (prev ?? []).map((s) => ({
          ...s,
          fieldIds: selected.has(s.id) ? Array.from(new Set([...s.fieldIds, id])) : s.fieldIds.filter((fid) => fid !== id),
        })),
      );
      setNotice({ tone: 'success', text: `${field?.fieldName ?? 'This field'} now offers ${selected.size} service${selected.size === 1 ? '' : 's'}.` });
    } catch (e) {
      setNotice({ tone: 'error', text: (e as Error).message });
    } finally {
      setSaving(false);
    }
  }

  if (error) {
    return (
      <OwnerMain>
        <OwnerHeader title="Field services" backTo="/owner/fields" />
        <ErrorState message={error} onRetry={() => setReloadKey((k) => k + 1)} />
      </OwnerMain>
    );
  }

  if (!field || !services) {
    return (
      <OwnerMain>
        <Skeleton className="h-10 w-1/2" />
        <Skeleton className="h-64" />
      </OwnerMain>
    );
  }

  const visible = services.filter((s) => selected.has(s.id) && s.status === 'Active').length;

  return (
    <OwnerMain>
      <OwnerHeader
        title={`${field.fieldName} · Services`}
        subtitle={`${centerName} · ${field.fieldType}. Tick the add-ons players can order when they book this field.`}
        backTo={`/owner/fields?center=${field.sportCenterId}`}
      />
      {notice && <FormAlert tone={notice.tone}>{notice.text}</FormAlert>}

      <Card className="flex flex-col gap-gutter-md">
        <div className="flex flex-wrap items-end justify-between gap-gutter-sm">
          <div>
            <h2 className="font-headline text-headline-md uppercase">Offered on this field</h2>
            <p className="font-body text-body-sm text-light-on-surface-variant">
              {selected.size} selected · {visible} visible to players. Inactive services stay hidden until they are reactivated.
            </p>
          </div>
          <button type="button" disabled={!dirty || saving} onClick={save} className={`${ctaButton} disabled:opacity-50 disabled:cursor-not-allowed`}>
            {saving ? 'Saving…' : dirty ? 'Save changes' : 'Saved'}
          </button>
        </div>

        {services.length === 0 ? (
          <p className="font-body text-body-md text-light-on-surface-variant py-gutter-md">
            {centerName} has no services yet. Add them on the center screen first.
          </p>
        ) : (
          <ul className="divide-y divide-light-outline-variant border-y border-light-outline-variant">
            {services.map((service) => {
              const others = service.fieldIds.filter((fid) => fid !== id).length;
              return (
                <li key={service.id}>
                  <label className={`flex flex-wrap items-center gap-gutter-md py-3 cursor-pointer ${service.status === 'Active' ? '' : 'opacity-60'}`}>
                    <input
                      type="checkbox"
                      checked={selected.has(service.id)}
                      onChange={() => toggle(service.id)}
                      aria-label={service.serviceName}
                      className="w-5 h-5 accent-light-primary shrink-0"
                    />
                    <span className="flex-1 min-w-[200px]">
                      <span className="block font-label text-label-lg text-light-on-surface">{service.serviceName}</span>
                      <span className="block font-body text-body-sm text-light-on-surface-variant">
                        {[service.type, others > 0 ? `also on ${others} other field${others === 1 ? '' : 's'}` : 'not on other fields']
                          .filter(Boolean)
                          .join(' · ')}
                      </span>
                    </span>
                    <span className="font-headline text-title-md tabular-nums whitespace-nowrap">{formatMoney(service.price)}</span>
                    <StatusPill status={service.status} />
                  </label>
                </li>
              );
            })}
          </ul>
        )}

        <p className="font-body text-body-sm text-light-on-surface-variant">
          To add, edit, or delete services, go to the center screen: <ManageServicesLink centerId={field.sportCenterId} centerName={centerName} />
        </p>
      </Card>
    </OwnerMain>
  );
}
