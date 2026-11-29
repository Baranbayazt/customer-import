/**
 * The demo accounts the API seeds, with the default passwords from .env.example (a test keeps the
 * two in step). This is a take-home demo: the defaults are already public in the repository, and a
 * changed .env simply makes the note out of date, never the login wrong.
 */
export const DEMO_ACCOUNTS = [
  { username: 'operator', password: 'operator-change-me', envVar: 'SEED_OPERATOR_PASSWORD', note: 'yalnız kendi yüklemelerini görür' },
  { username: 'operator2', password: 'operator2-change-me', envVar: 'SEED_OPERATOR2_PASSWORD', note: 'operator’ün yüklemelerini görmez' },
  { username: 'admin', password: 'admin-change-me', envVar: 'SEED_ADMIN_PASSWORD', note: 'herkesin yüklemelerini görür' },
  { username: 'pasif', password: 'pasif-change-me', envVar: 'SEED_INACTIVE_PASSWORD', note: 'pasif hesap, giriş yapamaz' },
] as const;
