import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { SESSION_EXPIRED_EVENT, getToken, setToken } from '../api/client';
import { authApi } from '../api/endpoints';

interface SessionUser {
  name: string;
  roles: string[];
}

interface AuthState {
  user: SessionUser | null;
  isSignedIn: boolean;
  /** Resolves with the signed-in user, so the caller can route by role. */
  signIn: (email: string, password: string) => Promise<SessionUser>;
  signOut: () => void;
  /** Keeps the top bar in step after the profile is saved. */
  updateName: (name: string) => void;
}

const USER_KEY = 'sm.user';
const REFRESH_KEY = 'sm.refreshToken';
const AuthContext = createContext<AuthState | null>(null);

function readStoredUser(): SessionUser | null {
  if (!getToken()) return null;
  try {
    const raw = localStorage.getItem(USER_KEY);
    return raw ? (JSON.parse(raw) as SessionUser) : null;
  } catch {
    return null;
  }
}

function store(key: string, value: string | null) {
  try {
    if (value === null) localStorage.removeItem(key);
    else localStorage.setItem(key, value);
  } catch {
    // Ignore blocked storage.
  }
}

// ASSUMPTION: The access token is not refreshed automatically yet; when it expires the API returns 401
// and the user signs in again. The refresh token is kept only so Sign out can revoke it.
export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<SessionUser | null>(readStoredUser);

  const signIn = useCallback(async (email: string, password: string) => {
    const result = await authApi.login(email, password);
    setToken(result.accessToken);
    store(REFRESH_KEY, result.refreshToken);
    const next = { name: result.name, roles: result.roles };
    store(USER_KEY, JSON.stringify(next));
    setUser(next);
    return next;
  }, []);

  const signOut = useCallback(() => {
    let refreshToken: string | null = null;
    try {
      refreshToken = localStorage.getItem(REFRESH_KEY);
    } catch {
      // Ignore blocked storage.
    }
    // Revoke the refresh token while the access token is still attached; failures do not block sign out.
    if (refreshToken) authApi.logout(refreshToken).catch(() => undefined);
    setToken(null);
    store(REFRESH_KEY, null);
    store(USER_KEY, null);
    setUser(null);
  }, []);

  // A 401 from any call means the access token is gone; show the signed-out state everywhere.
  useEffect(() => {
    const expire = () => {
      store(REFRESH_KEY, null);
      store(USER_KEY, null);
      setUser(null);
    };
    window.addEventListener(SESSION_EXPIRED_EVENT, expire);
    return () => window.removeEventListener(SESSION_EXPIRED_EVENT, expire);
  }, []);

  const updateName = useCallback((name: string) => {
    setUser((current) => {
      if (!current) return current;
      const next = { ...current, name };
      store(USER_KEY, JSON.stringify(next));
      return next;
    });
  }, []);

  const value = useMemo(
    () => ({ user, isSignedIn: user !== null, signIn, signOut, updateName }),
    [user, signIn, signOut, updateName],
  );
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}
