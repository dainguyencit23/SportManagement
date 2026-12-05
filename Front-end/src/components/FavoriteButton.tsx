import { useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import Icon from './Icon';

interface FavoriteButtonProps {
  isFavorite: boolean;
  onToggle: () => Promise<void>;
  className?: string;
}

/** Heart toggle. Guests are sent to sign in first because favorites belong to an account. */
export default function FavoriteButton({ isFavorite, onToggle, className = '' }: FavoriteButtonProps) {
  const { isSignedIn } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleClick() {
    if (!isSignedIn) {
      navigate(`/sign-in?redirect=${encodeURIComponent(location.pathname + location.search)}`);
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await onToggle();
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <button
      type="button"
      onClick={handleClick}
      disabled={busy}
      aria-pressed={isFavorite}
      aria-label={isFavorite ? 'Remove from favorites' : 'Add to favorites'}
      title={error ?? undefined}
      className={`inline-flex items-center justify-center w-9 h-9 rounded-full bg-light-surface-container-lowest shadow-sm transition-transform duration-state-change active:scale-95 disabled:opacity-60 ${
        isFavorite ? 'text-light-error' : 'text-light-on-surface-variant'
      } ${className}`}
    >
      <Icon name={isFavorite ? 'favorite' : 'favorite_border'} filled={isFavorite} className="text-title-md" />
    </button>
  );
}
