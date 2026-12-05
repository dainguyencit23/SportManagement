import { useEffect, useState, type FormEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { ownerCentersApi } from '../../api/endpoints';
import { FormAlert, TextField, outlineButton, primaryButton } from '../../components/Form';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { inputClass } from '../../components/OwnerParts';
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
        setLoaded(true);
      })
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setLoadError(e.message);
      });
    return () => controller.abort();
  }, [id]);

  const nameError = touched && !centerName.trim() ? 'Center name is required.' : null;
  const addressError = touched && !address.trim() ? 'Address is required.' : null;

  async function submit(event: FormEvent) {
    event.preventDefault();
    setTouched(true);
    if (!centerName.trim() || !address.trim()) return;
    setSaving(true);
    setError(null);
    const body = {
      centerName: centerName.trim(),
      address: address.trim(),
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
            <TextField label="Address *" value={address} maxLength={300} onChange={(e) => setAddress(e.target.value)} error={addressError} />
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
