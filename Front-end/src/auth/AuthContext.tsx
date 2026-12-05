import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from 'react';
import { getToken, setToken } from '../api/client';
import { authApi } from '../api/endpoints';

interface SessionUser {
  name: string;
  roles: string[];
}

interface AuthState {
  user: SessionUser | null;
  isSignedIn: boolean;
  signIn: (email: string, password: string) => Promise<void>;
  signOut: () => void;
}

const USER_KEY = 'sm.user';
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

// ASSUMPTION: Only the access token is kept for now. Refresh-token rotation comes with the Account screens (Stitch Prompt 1).
export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<SessionUser | null>(readStoredUser);

  const signIn = useCallback(async (email: string, password: string) => {
    const result = await authApi.login(email, password);
    setToken(result.accessToken);
    const next = { name: result.name, roles: result.roles };
    try {
      localStorage.setItem(USER_KEY, JSON.stringify(next));
    } catch {
      // Ignore blocked storage.
    }
    setUser(next);
  }, []);

  const signOut = useCallback(() => {
    setToken(null);
    try {
      localStorage.removeItem(USER_KEY);
    } catch {
      // Ignore blocked storage.
    }
    setUser(null);
  }, []);

  const value = useMemo(() => ({ user, isSignedIn: user !== null, signIn, signOut }), [user, signIn, signOut]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}
