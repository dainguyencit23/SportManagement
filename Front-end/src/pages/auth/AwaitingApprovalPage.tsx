import { Navigate, useNavigate } from 'react-router-dom';
import { clearPendingOwner, readPendingOwner } from '../../auth/pendingOwner';
import Icon from '../../components/Icon';
import { outlineButton } from '../../components/Form';
import { formatDate } from '../../lib/format';

/** Stitch screen "awaiting_approval_owner". */
export default function AwaitingApprovalPage() {
  const navigate = useNavigate();
  const owner = readPendingOwner();
  if (!owner) return <Navigate to="/sign-in" replace />;

  function leave() {
    clearPendingOwner();
    navigate('/sign-in', { replace: true });
  }

  return (
    <main className="min-h-screen flex flex-col items-center justify-center px-page-margin py-gutter-xl bg-light-surface">
      <div className="w-full max-w-md flex flex-col gap-gutter-xl">
        <div className="flex items-center justify-center gap-gutter-sm">
          <span className="inline-flex items-center justify-center w-10 h-10 rounded-md bg-light-primary text-light-on-primary shadow-sm">
            <Icon name="sports_soccer" className="text-title-lg" />
          </span>
          <span className="font-headline text-title-lg text-light-on-surface">SportManagement</span>
        </div>
        <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-xl flex flex-col items-center text-center gap-gutter-lg">
          <span className="inline-flex items-center justify-center w-16 h-16 rounded-full bg-status-amber-bg text-status-amber-text">
            <Icon name="hourglass_top" className="text-display-lg-mobile" />
          </span>
          <div className="flex flex-col items-center gap-gutter-sm">
            <span className="inline-flex items-center px-3 py-1 rounded-full bg-status-amber-bg text-status-amber-text font-label text-label-md">
              Pending Admin Approval
            </span>
            <h1 className="font-headline text-headline-lg text-light-on-surface text-balance">Your Owner account is under review</h1>
            <p className="font-body text-body-md text-light-on-surface-variant text-pretty">
              Thank you for registering as a sports center owner. An Admin must approve your account before you can create centers,
              manage fields, and accept bookings.
            </p>
          </div>
          <div className="w-full rounded bg-light-surface-container-low p-gutter-md text-left flex flex-col gap-1">
            <span className="font-label text-label-sm text-light-on-surface-variant">Registered account</span>
            <span className="font-label text-label-lg text-light-on-surface break-words">
              {owner.name ? `${owner.name} · ${owner.email}` : owner.email}
            </span>
            {owner.submittedAt && (
              <span className="font-body text-body-sm text-light-on-surface-variant tabular-nums">Submitted on {formatDate(owner.submittedAt)}</span>
            )}
          </div>
          <button type="button" onClick={leave} className={`w-full ${outlineButton}`}>
            <Icon name="logout" className="text-title-md" />
            Sign out
          </button>
        </section>
      </div>
    </main>
  );
}
