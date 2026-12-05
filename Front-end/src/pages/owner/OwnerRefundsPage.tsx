import { useCallback, useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { ownerRefundsApi } from '../../api/endpoints';
import { RefundStatus, type OwnerRefundRow, type PagedResult, type RefundDetail } from '../../api/types';
import { FormAlert } from '../../components/Form';
import { OwnerHeader, OwnerMain } from '../../components/OwnerLayout';
import { ReasonForm, smallDangerButton, smallPrimaryButton } from '../../components/OwnerParts';
import Pagination from '../../components/Pagination';
import { RefundStatusChip } from '../../components/StatusChips';
import { Card, ErrorState, Skeleton } from '../../components/States';
import { bookingReference, formatDate, formatDateTime, formatMoney, parseUtc } from '../../lib/format';
import { announceOwnerDataChanged } from '../../lib/owner';

type Tab = 'pending' | 'failed';

/** Stitch screen "owner_pending_refunds": approve or reject requests; retry failed refunds. */
export default function OwnerRefundsPage() {
  const [params, setParams] = useSearchParams();
  const tab: Tab = params.get('tab') === 'failed' ? 'failed' : 'pending';
  const [page, setPage] = useState(1);
  const [data, setData] = useState<PagedResult<OwnerRefundRow> | null>(null);
  const [counts, setCounts] = useState<{
    pending: number | null;
    failed: number | null;
  }>({ pending: null, failed: null });
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [rejectingId, setRejectingId] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [notice, setNotice] = useState<{
    tone: 'success' | 'error';
    text: string;
  } | null>(null);

  const reload = useCallback(() => setReloadKey((k) => k + 1), []);

  useEffect(() => {
    const controller = new AbortController();
    Promise.all([ownerRefundsApi.pending(1, 1, controller.signal), ownerRefundsApi.failed(1, 1, controller.signal)])
      .then(([p, f]) => setCounts({ pending: p.totalCount, failed: f.totalCount }))
      .catch(() => undefined);
    return () => controller.abort();
  }, [reloadKey]);

  useEffect(() => {
    const controller = new AbortController();
    setData(null);
    setError(null);
    (tab === 'pending' ? ownerRefundsApi.pending : ownerRefundsApi.failed)(page, 20, controller.signal)
      .then(setData)
      .catch((e: Error) => {
        if (e.name !== 'AbortError') setError(e.message);
      });
    return () => controller.abort();
  }, [tab, page, reloadKey]);

  function switchTab(next: Tab) {
    setParams(next === 'failed' ? { tab: 'failed' } : {}, { replace: true });
    setPage(1);
    setRejectingId(null);
    setNotice(null);
  }

  async function act(row: OwnerRefundRow, action: () => Promise<RefundDetail>, done: string) {
    setBusyId(row.refundId);
    setNotice(null);
    try {
      const refund = await action();
      // Approve and retry call the gateway at once; it can still refuse, and the refund then lands in Failed.
      if (refund.status === RefundStatus.Failed) {
        setNotice({
          tone: 'error',
          text: `VNPay refused the ${formatMoney(row.amount)} refund${refund.gatewayResponseCode ? ` (code ${refund.gatewayResponseCode})` : ''}. It is listed under Failed; retry it later.`,
        });
      } else {
        setNotice({ tone: 'success', text: done });
      }
      setRejectingId(null);
      announceOwnerDataChanged();
      reload();
    } catch (e) {
      setNotice({ tone: 'error', text: (e as Error).message });
    } finally {
      setBusyId(null);
    }
  }

  return (
    <OwnerMain>
      <OwnerHeader title={tab === 'pending' ? 'Pending refunds' : 'Failed refunds'} subtitle="Refund requests for bookings at your sport centers." />

      <div role="tablist" className="flex gap-gutter-sm border-b border-light-surface-variant">
        {(['pending', 'failed'] as const).map((key) => {
          const selected = tab === key;
          const count = counts[key];
          return (
            <button
              key={key}
              type="button"
              role="tab"
              aria-selected={selected}
              onClick={() => switchTab(key)}
              className={`px-gutter-md py-2.5 -mb-px border-b-2 font-label text-label-lg ${
                selected ? 'border-light-primary text-light-primary' : 'border-transparent text-light-on-surface-variant hover:text-light-on-surface'
              }`}
            >
              {key === 'pending' ? 'Pending' : 'Failed'}
              {count !== null && ` (${count})`}
            </button>
          );
        })}
      </div>

      {notice && <FormAlert tone={notice.tone}>{notice.text}</FormAlert>}

      <Card>
        {error && <ErrorState message={error} onRetry={reload} />}
        {!error && !data && [0, 1, 2].map((i) => <Skeleton key={i} className="h-12 mb-2" />)}
        {data && data.items.length === 0 && (
          <p className="font-body text-body-md text-light-on-surface-variant py-gutter-md">
            {tab === 'pending' ? 'No refund requests are waiting for you.' : 'No failed refunds. Everything went through.'}
          </p>
        )}
        {data && data.items.length > 0 && (
          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse min-w-[640px] [&_th]:pr-3 [&_td]:pr-3">
              <thead>
                <tr className="border-b border-light-surface-variant font-label text-label-md text-light-on-surface-variant">
                  <th className="py-2.5">Player</th>
                  <th className="py-2.5">Booking date</th>
                  <th className="py-2.5">Booking</th>
                  <th className="py-2.5">Amount</th>
                  <th className="py-2.5">{tab === 'pending' ? 'Reason' : 'Status'}</th>
                  <th className="py-2.5">Requested at</th>
                  <th className="py-2.5 text-right">{tab === 'pending' ? 'Actions' : 'Action'}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-light-surface-container-low font-body text-body-md">
                {data.items.map((row) => {
                  const requested = parseUtc(row.createdAt);
                  const busy = busyId === row.refundId;
                  return [
                    <tr key={row.refundId} className="align-top">
                      <td className="py-3 font-label text-label-lg">{row.playerName ?? '—'}</td>
                      <td className="py-3 tabular-nums whitespace-nowrap">{row.bookingDate ? formatDate(row.bookingDate) : '—'}</td>
                      <td className="py-3">
                        <Link to={`/owner/bookings?booking=${row.bookingId}`} className="text-light-primary hover:underline tabular-nums whitespace-nowrap">
                          {bookingReference(row.bookingId)}
                        </Link>
                      </td>
                      <td className="py-3 tabular-nums whitespace-nowrap font-label text-label-lg">{formatMoney(row.amount)}</td>
                      <td className="py-3 max-w-[200px]">
                        {tab === 'pending' ? (
                          (row.reason ?? '—')
                        ) : (
                          <div className="flex flex-col gap-1">
                            <RefundStatusChip status={row.status} />
                            {row.gatewayResponseCode && (
                              <span className="font-body text-body-sm text-light-on-surface-variant">Gateway code {row.gatewayResponseCode}</span>
                            )}
                          </div>
                        )}
                      </td>
                      <td className="py-3 tabular-nums whitespace-nowrap">{requested ? formatDateTime(requested) : '—'}</td>
                      <td className="py-3">
                        <div className="flex justify-end gap-2">
                          {tab === 'pending' ? (
                            <>
                              <button
                                type="button"
                                disabled={busy}
                                onClick={() =>
                                  act(row, () => ownerRefundsApi.approve(row.refundId), `Refund of ${formatMoney(row.amount)} approved and sent to VNPay.`)
                                }
                                className={smallPrimaryButton}
                              >
                                {busy && rejectingId !== row.refundId ? 'Approving…' : 'Approve'}
                              </button>
                              <button type="button" disabled={busy} onClick={() => setRejectingId(row.refundId)} className={smallDangerButton}>
                                Reject
                              </button>
                            </>
                          ) : (
                            <button
                              type="button"
                              disabled={busy}
                              onClick={() => act(row, () => ownerRefundsApi.retry(row.refundId), 'Refund sent to VNPay again.')}
                              className={smallPrimaryButton}
                            >
                              {busy ? 'Retrying…' : 'Retry'}
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>,
                    rejectingId === row.refundId && (
                      <tr key={`${row.refundId}-reject`}>
                        <td colSpan={7} className="pb-3">
                          <ReasonForm
                            label={`Why are you rejecting the ${formatMoney(row.amount)} refund for ${row.playerName ?? 'this player'}?`}
                            submitLabel="Reject refund"
                            danger
                            busy={busy}
                            onCancel={() => setRejectingId(null)}
                            onSubmit={(reason) =>
                              act(row, () => ownerRefundsApi.reject(row.refundId, reason), 'Refund request rejected. The player was notified.')
                            }
                          />
                        </td>
                      </tr>
                    ),
                  ];
                })}
              </tbody>
            </table>
          </div>
        )}
        {data && <Pagination page={page} totalPages={data.totalPages} onChange={setPage} />}
      </Card>
    </OwnerMain>
  );
}
