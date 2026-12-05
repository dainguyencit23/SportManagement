import Icon from './Icon';

interface PaginationProps {
  page: number;
  totalPages: number;
  onChange: (page: number) => void;
  variant?: 'numbers' | 'compact';
}

const navClass =
  'inline-flex items-center gap-1 px-gutter-md py-2 rounded border border-light-outline-variant font-label text-label-md disabled:bg-light-surface-container-low disabled:text-light-on-surface-variant disabled:cursor-not-allowed bg-light-surface-container-lowest text-light-on-surface hover:bg-light-surface-container-low';

export default function Pagination({ page, totalPages, onChange, variant = 'numbers' }: PaginationProps) {
  if (totalPages <= 1) return null;
  const pages = pageWindow(page, totalPages);

  return (
    <nav aria-label="Pagination" className="flex items-center justify-between pt-gutter-sm">
      <button type="button" disabled={page <= 1} onClick={() => onChange(page - 1)} className={navClass}>
        <Icon name="chevron_left" className="text-body-md" />
        <span>Previous</span>
      </button>
      {variant === 'compact' ? (
        <span className="font-label text-label-md text-light-on-surface-variant tabular-nums">
          Page {page} of {totalPages}
        </span>
      ) : (
        <div className="flex items-center gap-1">
          {pages.map((p) => (
            <button
              key={p}
              type="button"
              aria-current={p === page ? 'page' : undefined}
              onClick={() => onChange(p)}
              className={`w-9 h-9 rounded font-label text-label-md tabular-nums ${
                p === page
                  ? 'bg-light-primary text-light-on-primary'
                  : 'bg-light-surface-container-lowest border border-light-outline-variant text-light-on-surface hover:bg-light-surface-container-low'
              }`}
            >
              {p}
            </button>
          ))}
        </div>
      )}
      <button type="button" disabled={page >= totalPages} onClick={() => onChange(page + 1)} className={navClass}>
        <span>Next</span>
        <Icon name="chevron_right" className="text-body-md" />
      </button>
    </nav>
  );
}

function pageWindow(page: number, total: number) {
  const start = Math.max(1, Math.min(page - 1, total - 2));
  const end = Math.min(total, start + 2);
  return Array.from({ length: end - start + 1 }, (_, i) => start + i);
}
