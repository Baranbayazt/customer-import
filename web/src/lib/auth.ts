import { useSyncExternalStore } from 'react';

export interface Session {
  token: string;
  username: string;
}

const STORAGE_KEY = 'customer-import.session';
const listeners = new Set<() => void>();
let current: Session | null = read();
let expired = false;
let loggedOut = false;
let expiredUser: string | null = null;

function read(): Session | null {
  try {
    const raw = sessionStorage.getItem(STORAGE_KEY);
    return raw ? (JSON.parse(raw) as Session) : null;
  } catch {
    return null;
  }
}

function write(next: Session | null) {
  current = next;
  try {
    if (next) sessionStorage.setItem(STORAGE_KEY, JSON.stringify(next));
    else sessionStorage.removeItem(STORAGE_KEY);
  } catch {
    // Storage can be blocked (private mode); the in-memory session still works for this tab.
  }
  listeners.forEach((listener) => listener());
}

export const session = {
  get: () => current,
  start(next: Session) {
    expired = false;
    loggedOut = false;
    write(next);
  },
  end(isExpired = false) {
    expired = isExpired;
    expiredUser = isExpired ? (current?.username ?? null) : null;
    write(null);
  },
  /** The user signed out on purpose: the next sign-in starts on the home page, not on their last page. */
  logout() {
    expired = false;
    expiredUser = null;
    loggedOut = true;
    write(null);
  },
  /** Whose session expired last: only that user is taken back to the page they were on. */
  expiredUser: () => expiredUser,
  isLoggedOut: () => loggedOut,
  /** True when the last session ended because the server rejected the token, so login can say why. */
  isExpired: () => expired,
  subscribe(listener: () => void) {
    listeners.add(listener);
    return () => {
      listeners.delete(listener);
    };
  },
};

export function useSession() {
  return useSyncExternalStore(session.subscribe, session.get);
}
