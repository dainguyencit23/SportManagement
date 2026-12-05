import { useCallback, useEffect, useState } from 'react';
import { favoritesApi } from '../api/endpoints';
import type { FavoriteResponse } from '../api/types';
import { useAuth } from '../auth/AuthContext';

/** The signed-in player's favorites, keyed by sport center id, with add/remove helpers. */
export function useFavorites() {
  const { isSignedIn } = useAuth();
  const [favorites, setFavorites] = useState<FavoriteResponse[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const reload = useCallback(async (signal?: AbortSignal) => {
    if (!isSignedIn) {
      setFavorites([]);
      return;
    }
    setLoading(true);
    setError(null);
    try {
      setFavorites(await favoritesApi.mine(signal));
    } catch (e) {
      if ((e as Error).name !== 'AbortError') setError((e as Error).message);
    } finally {
      setLoading(false);
    }
  }, [isSignedIn]);

  useEffect(() => {
    const controller = new AbortController();
    void reload(controller.signal);
    return () => controller.abort();
  }, [reload]);

  const findByCenter = useCallback(
    (sportCenterId: string) => favorites.find((fav) => fav.sportCenter.id === sportCenterId),
    [favorites],
  );

  const toggle = useCallback(
    async (sportCenterId: string) => {
      const existing = favorites.find((fav) => fav.sportCenter.id === sportCenterId);
      if (existing) {
        await favoritesApi.remove(existing.id);
        setFavorites((list) => list.filter((fav) => fav.id !== existing.id));
      } else {
        const added = await favoritesApi.add(sportCenterId);
        setFavorites((list) => [added, ...list]);
      }
    },
    [favorites],
  );

  const remove = useCallback(async (favoriteId: string) => {
    await favoritesApi.remove(favoriteId);
    setFavorites((list) => list.filter((fav) => fav.id !== favoriteId));
  }, []);

  return { favorites, loading, error, reload, findByCenter, toggle, remove };
}
