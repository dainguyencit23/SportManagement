import { useEffect, useState, type FormEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { adminUnitsApi, ownerCentersApi } from '../../api/endpoints';
import type { Province, Ward } from '../../api/types';
import { FormAlert, TextField, outlineButton, primaryButton } from '../../components/Form';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { SelectField, inputClass } from '../../components/OwnerParts';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { announceOwnerDataChanged } from '../../lib/owner';

/** Stitch screen "owner_create_edit_center": one form for /owner/centers/new and /owner/centers/:id/edit. */
export default function OwnerCenterFormPage() {
  const { id } = useParams();
  const isEdit = !!id;
  const navigate = useNavigate();
  const [centerName, setCenterName] = useState('');
  const [address, setAddress] = useState('');
  const [description, setDescription] = useState('');
  const [provinceCode, setProvinceCode] = useState('');
  const [wardCode, setWardCode] = useState('');
  const [provinces, setProvinces] = useState<Province[]>([]);
  const [wards, setWards] = useState<Ward[]>([]);
  const [wardsLoading, setWardsLoading] = useState(false);
  const [unitsError, setUnitsError] = useState<string | null>(null);
  const [loaded, setLoaded] = useState(!isEdit);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [touched, setTouched] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!id) return;
    const controller = new AbortController();
    ownerCentersApi
      .get(id, controller.signal)
      .then((center) => {
        setCenterName(center.centerName);
        setAddress(center.address);
        setDescription(center.description ?? '');
        setProvinceCode(center.provinceCode ?? '');
        setWardCode(center.wardCode ?? '');
        setLoaded(true);
      })
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setLoadError(e.message);
      });
    return () => controller.abort();
  }, [id]);

  useEffect(() => {
    const controller = new AbortController();
    adminUnitsApi
      .provinces(controller.signal)
      .then(setProvinces)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setUnitsError(e.message);
      });
    return () => controller.abort();
  }, []);

  // The ward list depends on the province; the API returns only that province's wards.
  useEffect(() => {
    setWards([]);
    if (!provinceCode) return;
    const controller = new AbortController();
    setWardsLoading(true);
    adminUnitsApi
      .wards(provinceCode, controller.signal)
      .then((list) => {
        setWards(list);
        setWardsLoading(false);
      })
      .catch((e: Error) => {
        if (e.name !== 'AbortError') {
          setUnitsError(e.message);
          setWardsLoading(false);
        }
      });
    return () => controller.abort();
  }, [provinceCode]);

  function changeProvince(code: string) {
    setProvinceCode(code);
    setWardCode(''); // a ward of the old province must not stay selected
  }

  const nameError = touched && !centerName.trim() ? 'Center name is required.' : null;
  const addressError = touched && !address.trim() ? 'Street address is required.' : null;
  const provinceError = touched && !provinceCode ? 'Choose the province or city.' : null;
  const wardError = touched && provinceCode && !wardCode ? 'Choose the ward or commune.' : null;
  const wardName = wards.find((w) => w.code === wardCode)?.name;
  const provinceName = provinces.find((p) => p.code === provinceCode)?.name;
  const preview = [address.trim(), wardName, provinceName].filter(Boolean).join(', ');

  async function submit(event: FormEvent) {
    event.preventDefault();
    setTouched(true);
    if (!centerName.trim() || !address.trim() || !provinceCode || !wardCode) return;
    setSaving(true);
    setError(null);
    const body = {
      centerName: centerName.trim(),
      address: address.trim(),
      wardCode,
      description: description.trim() || null,
    };
    try {
      const saved = isEdit ? await ownerCentersApi.update(id, body) : await ownerCentersApi.create(body);
      announceOwnerDataChanged();
      navigate(`/owner/centers/${saved.id}`, { replace: true });
    } catch (e) {
      setError((e as Error).message);
      setSaving(false);
    }
  }

  const backTo = isEdit ? `/owner/centers/${id}` : '/owner/centers';

  return (
    <OwnerMain narrow>
      <OwnerHeader title={isEdit ? 'Edit sport center' : 'Create sport center'} backTo={backTo} />
      {loadError && <ErrorState message={loadError} />}
      {!loadError && !loaded && <Skeleton className="h-80" />}
      {loaded && (
        <Card className="p-gutter-xl">
          <form onSubmit={submit} noValidate className="flex flex-col gap-gutter-md">
            {error && <FormAlert>{error}</FormAlert>}
            <TextField label="Center name *" value={centerName} maxLength={200} onChange={(e) => setCenterName(e.target.value)} error={nameError} />
            {unitsError && <FormAlert>Could not load provinces and wards: {unitsError}</FormAlert>}
            {isEdit && loaded && !wardCode && !provinceCode && (
              <p className="rounded bg-light-surface-container-low px-gutter-md py-2 font-body text-body-md text-light-on-surface">
                This center has no ward yet. Choose its province and ward so replacement offers can find it by location.
              </p>
            )}
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-gutter-md">
              <div className="flex flex-col gap-1">
                <SelectField label="Province / City *" value={provinceCode} onChange={changeProvince}>
                  <option value="">{provinces.length ? 'Choose a province or city' : 'Loading…'}</option>
                  {provinces.map((p) => (
                    <option key={p.code} value={p.code}>
                      {p.name}
                    </option>
                  ))}
                </SelectField>
                {provinceError && <span className="font-label text-label-sm text-light-error">{provinceError}</span>}
              </div>
              <div className="flex flex-col gap-1">
                <SelectField label="Ward / Commune *" value={wardCode} onChange={setWardCode}>
                  <option value="">{!provinceCode ? 'Choose the province first' : wardsLoading ? 'Loading…' : `Choose a ward (${wards.length})`}</option>
                  {wards.map((w) => (
                    <option key={w.code} value={w.code}>
                      {w.name}
                    </option>
                  ))}
                </SelectField>
                {wardError && <span className="font-label text-label-sm text-light-error">{wardError}</span>}
              </div>
            </div>
            <TextField
              label="Street address *"
              value={address}
              maxLength={300}
              placeholder="House number and street, e.g. 12 Nguyễn Du"
              onChange={(e) => setAddress(e.target.value)}
              error={addressError}
            />
            {preview && wardName && (
              <p className="font-body text-body-sm text-light-on-surface-variant">
                Shown to players as: <span className="text-light-on-surface">{preview}</span>
              </p>
            )}
            <label className="flex flex-col gap-1.5">
              <span className="font-label text-label-md text-light-on-surface">Description</span>
              <textarea
                rows={4}
                maxLength={2000}
                value={description}
                onChange={(e) => setDescription(e.target.value)}
                placeholder="Surfaces, lighting, amenities, opening hours…"
                className={`w-full ${inputClass} py-2.5`}
              />
            </label>
            {!isEdit && <p className="font-body text-body-sm text-light-on-surface-variant">After saving you can add photos and fields to the center.</p>}
            <div className="pt-gutter-sm flex items-center justify-end gap-gutter-sm">
              <Link to={backTo} className={outlineButton}>
                Cancel
              </Link>
              <button type="submit" disabled={saving} className={primaryButton}>
                {saving ? 'Saving…' : 'Save center'}
              </button>
            </div>
          </form>
        </Card>
      )}
    </OwnerMain>
  );
}
