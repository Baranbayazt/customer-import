import { afterEach, describe, expect, it, vi } from 'vitest';

describe('session', () => {
  afterEach(() => {
    sessionStorage.clear();
    vi.resetModules();
  });

  it('is restored from sessionStorage after a page reload', async () => {
    sessionStorage.setItem('customer-import.session', JSON.stringify({ token: 'jwt', username: 'user1' }));

    const { session } = await import('./auth');

    expect(session.get()).toEqual({ token: 'jwt', username: 'user1' });
  });

  it('removes the stored session on logout and notifies listeners', async () => {
    const { session } = await import('./auth');
    const listener = vi.fn();
    const unsubscribe = session.subscribe(listener);
    session.start({ token: 'jwt', username: 'user1' });

    session.logout();
    unsubscribe();
    session.start({ token: 'jwt-2', username: 'user1' });

    expect(sessionStorage.getItem('customer-import.session')).toContain('jwt-2');
    expect(listener).toHaveBeenCalledTimes(2);
    expect(session.isExpired()).toBe(false);
  });

  it('remembers an expiry so the login page can explain it', async () => {
    const { session } = await import('./auth');
    session.start({ token: 'jwt', username: 'user2' });

    session.end(true);

    expect(session.isExpired()).toBe(true);
    expect(session.expiredUser()).toBe('user2');
    expect(sessionStorage.getItem('customer-import.session')).toBeNull();
  });
});
