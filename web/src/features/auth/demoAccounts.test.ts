import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';
import { DEMO_ACCOUNTS } from './demoAccounts';

describe('DEMO_ACCOUNTS', () => {
  it('shows the same default passwords as .env.example', () => {
    const env = Object.fromEntries(
      readFileSync(resolve(__dirname, '../../../../.env.example'), 'utf8')
        .split('\n')
        .filter((line) => line.includes('=') && !line.startsWith('#'))
        .map((line) => line.split('=', 2) as [string, string]),
    );

    expect(DEMO_ACCOUNTS.map((a) => [a.username, env[a.envVar]])).toEqual(
      DEMO_ACCOUNTS.map((a) => [a.username, a.password]),
    );
    expect(DEMO_ACCOUNTS.map((a) => a.username)).toEqual(['operator', 'operator2', 'admin', 'pasif']);
  });
});
