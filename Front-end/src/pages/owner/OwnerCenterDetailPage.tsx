import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { ownerCentersApi, ownerFieldsApi } from '../../api/endpoints';
import type { FieldResponse, SportCenterResponse } from '../../api/types';
import CenterImage from '../../components/CenterImage';
import CenterServicesCard from '../../components/CenterServicesCard';
import { FormAlert } from '../../components/Form';
import Icon from '../../components/Icon';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { StatusPill, inputClass } from '../../components/OwnerParts';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { formatMoney } from '../../lib/format';
import { announceOwnerDataChanged } from '../../lib/owner';

/** Stitch screen "owner_center_detail": images, fields at the center, edit and delete. */
export default function OwnerCenterDetailPage() {
  const { id = '' } = useParams();
  const navigate = useNavigate();
  const [center, setCenter] = useState<SportCenterResponse | null>(null);
  const [fields, setFields] = useState<FieldResponse[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  const [confirmDelete, setConfirmDelete] = useState(false);
  const [deleting, setDeleting] = useState(false);
  const [deleteError, setDeleteError] = useState<string | null>(null);

  const [imageUrl, setImageUrl] = useState('');
  const [imageBusy, setImageBusy] = useState(false);
  const [imageError, setImageError] = useState<string | null>(null);

  const reload = useCallback(() => setReloadKey((k) => k + 1), []);

  useEffect(() => {
    const controller = new AbortController();
    setError(null);
    Promise.all([ownerCentersApi.get(id, controller.signal), ownerFieldsApi.mine(id, controller.signal)])
      .then(([c, f]) => {
        setCenter(c);
        setFields(f);
      })
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [id, reloadKey]);

  async function deleteCenter() {
    setDeleting(true);
    setDeleteError(null);
    try {
      await ownerCentersApi.remove(id);
      announceOwnerDataChanged();
      navigate('/owner/centers', { replace: true });
    } catch (e) {
      setDeleteError((e as Error).message);
      setDeleting(false);
    }
  }

  async function addImage(event: FormEvent) {
    event.preventDefault();
    const url = imageUrl.trim();
    if (!/^https?:\/\/\S+$/i.test(url)) {
      setImageError('Enter a full image URL starting with http:// or https://.');
      return;
    }
    setImageBusy(true);
    setImageError(null);
    try {
      await ownerCentersApi.addImage(id, url);
      setImageUrl('');
      reload();
    } catch (e) {
      setImageError((e as Error).message);
    } finally {
      setImageBusy(false);
    }
  }

  async function removeImage(imageId: string) {
    setImageError(null);
    try {
      await ownerCentersApi.removeImage(id, imageId);
      reload();
    } catch (e) {
      setImageError((e as Error).message);
    }
  }

  const listedFields = fields?.filter((f) => f.status !== 'Inactive');

  return (
    <OwnerMain>
      <OwnerHeader
        title={center?.centerName ?? 'Sport center'}
        subtitle={center?.fullAddress || center?.address}
        backTo="/owner/centers"
        actions={
          center && (
            <>
              <StatusPill status={center.status} />
              <Link
                to={`/owner/centers/${id}/edit`}
                className="px-gutter-md py-2 rounded border border-light-outline-variant bg-light-surface-container-lowest text-light-on-surface font-label text-label-md hover:bg-light-surface-container-low"
              >
                Edit info
              </Link>
              <button
                type="button"
                onClick={() => {
                  setConfirmDelete((open) => !open);
                  setDeleteError(null);
                }}
                className="px-gutter-md py-2 rounded border border-light-error text-light-error font-label text-label-md hover:bg-light-error-container"
              >
                Delete center
              </button>
            </>
          )
        }
      />

      {error && <ErrorState message={error} onRetry={reload} />}
      {!error && !center && <Skeleton className="h-96" />}

      {center && confirmDelete && (
        <section
          role="alertdialog"
          aria-label="Confirm delete"
          className="rounded-md bg-light-error-container text-light-on-error-container p-gutter-lg flex flex-col gap-gutter-sm"
        >
          <div className="flex flex-wrap items-center justify-between gap-gutter-md">
            <div>
              <div className="font-title text-title-md">Confirm delete {center.centerName}?</div>
              <div className="font-body text-body-sm">The center is removed from search. It is blocked while the center has upcoming confirmed bookings.</div>
            </div>
            <div className="flex items-center gap-gutter-sm shrink-0">
              <button
                type="button"
                onClick={() => setConfirmDelete(false)}
                className="px-gutter-md py-2 rounded bg-light-surface-container-lowest text-light-on-surface font-label text-label-md"
              >
                Cancel
              </button>
              <button
                type="button"
                disabled={deleting}
                onClick={deleteCenter}
                className="px-gutter-md py-2 rounded bg-light-error text-light-on-error font-label text-label-md disabled:opacity-60"
              >
                {deleting ? 'Deleting…' : 'Confirm delete'}
              </button>
            </div>
          </div>
          {deleteError && (
            <p role="alert" className="flex items-center gap-gutter-sm font-label text-label-md">
              <Icon name="block" className="text-title-md" />
              {deleteError}
            </p>
          )}
        </section>
      )}

      {center && (
        <>
          <Card className="flex flex-col gap-gutter-md">
            <div className="flex flex-wrap items-center justify-between gap-gutter-md">
              <h2 className="font-title text-title-lg text-light-on-surface">Image manager</h2>
              <form onSubmit={addImage} className="flex flex-wrap items-center gap-gutter-sm">
                <input
                  type="url"
                  aria-label="Image URL"
                  value={imageUrl}
                  onChange={(e) => setImageUrl(e.target.value)}
                  placeholder="https://example.com/pitch.jpg"
                  className={`w-72 max-w-full ${inputClass} py-1.5 text-body-sm`}
                />
                <button
                  type="submit"
                  disabled={imageBusy || !imageUrl.trim()}
                  className="px-gutter-md py-1.5 rounded bg-light-primary text-light-on-primary font-label text-label-md disabled:opacity-60"
                >
                  {imageBusy ? 'Adding…' : 'Add image'}
                </button>
              </form>
            </div>
            {imageError && <FormAlert>{imageError}</FormAlert>}
            {(center.images ?? []).length === 0 ? (
              <p className="font-body text-body-md text-light-on-surface-variant">
                No images yet. Paste a public image URL to add the first one; it becomes the center thumbnail.
              </p>
            ) : (
              <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-3 gap-gutter-md">
                {(center.images ?? []).map((image) => (
                  <div key={image.id} className="relative rounded overflow-hidden border border-light-surface-variant aspect-video">
                    <CenterImage src={image.imageUrl} alt={`${center.centerName} photo`} />
                    <button
                      type="button"
                      aria-label="Delete image"
                      onClick={() => removeImage(image.id)}
                      className="absolute top-2 right-2 w-8 h-8 rounded-full bg-light-surface-container-lowest text-light-error shadow-sm flex items-center justify-center hover:bg-light-error-container"
                    >
                      <Icon name="delete" className="text-body-md" />
                    </button>
                  </div>
                ))}
              </div>
            )}
          </Card>

          {center.description && (
            <Card className="flex flex-col gap-gutter-sm">
              <h2 className="font-title text-title-lg text-light-on-surface">About</h2>
              <p className="font-body text-body-md text-light-on-surface-variant whitespace-pre-line">{center.description}</p>
            </Card>
          )}

          <Card className="flex flex-col gap-gutter-md">
            <div className="flex items-center justify-between">
              <h2 className="font-title text-title-lg text-light-on-surface">Fields at this center</h2>
              <Link to={`/owner/fields?center=${id}`} className="font-label text-label-md text-light-primary hover:underline">
                Manage fields
              </Link>
            </div>
            {listedFields && listedFields.length === 0 ? (
              <p className="font-body text-body-md text-light-on-surface-variant">
                No fields yet.{' '}
                <Link to={`/owner/fields?center=${id}`} className="font-label text-light-primary hover:underline">
                  Add a field
                </Link>
              </p>
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-left border-collapse min-w-[480px]">
                  <thead>
                    <tr className="border-b border-light-surface-variant font-label text-label-md text-light-on-surface-variant">
                      <th className="py-2">Field</th>
                      <th className="py-2">Type</th>
                      <th className="py-2">Price / hr</th>
                      <th className="py-2">Status</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-light-surface-container-low font-body text-body-md">
                    {listedFields?.map((f) => (
                      <tr key={f.id}>
                        <td className="py-3 font-label text-label-lg">{f.fieldName}</td>
                        <td className="py-3">{f.fieldType}</td>
                        <td className="py-3 tabular-nums">{formatMoney(f.pricePerSlot)}</td>
                        <td className="py-3">
                          <StatusPill status={f.status} />
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Card>

          <div id="services" className="scroll-mt-gutter-lg">
            <CenterServicesCard centerId={center.id} centerName={center.centerName} fields={fields ?? []} />
          </div>
        </>
      )}
    </OwnerMain>
  );
}
