/**
 * The demo accounts the API seeds, with the default passwords from .env.example (a test keeps the
 * two in step). This is a take-home demo: the defaults are already public in the repository, and a
 * changed .env simply makes the note out of date, never the login wrong.
 */
export const DEMO_ACCOUNTS = [
  { username: 'admin', password: 'admin-change-me', envVar: 'SEED_ADMIN_PASSWORD', note: 'herkesin yüklemelerini görür' },
  { username: 'user1', password: 'user1-change-me', envVar: 'SEED_USER1_PASSWORD', note: 'yalnız kendi yüklemelerini görür' },
  { username: 'user2', password: 'user2-change-me', envVar: 'SEED_USER2_PASSWORD', note: 'yalnız kendi yüklemelerini görür' },
] as const;
