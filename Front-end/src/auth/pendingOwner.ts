// The Awaiting approval screen has no API to call (a Pending owner cannot sign in), so Sign up and
// Sign in leave the details it shows here for the rest of the browser session.
export interface PendingOwner {
  name?: string;
  email: string;
  submittedAt?: string;
}

const KEY = 'sm.pendingOwner';

export function savePendingOwner(owner: PendingOwner) {
  try {
    sessionStorage.setItem(KEY, JSON.stringify(owner));
  } catch {
    // Ignore blocked storage.
  }
}

export function readPendingOwner(): PendingOwner | null {
  try {
    const raw = sessionStorage.getItem(KEY);
    return raw ? (JSON.parse(raw) as PendingOwner) : null;
  } catch {
    return null;
  }
}

export function clearPendingOwner() {
  try {
    sessionStorage.removeItem(KEY);
  } catch {
    // Ignore blocked storage.
  }
}

/** The message AuthService returns when a Pending owner signs in. */
export const PENDING_APPROVAL_MESSAGE = 'Your account is awaiting admin approval.';
