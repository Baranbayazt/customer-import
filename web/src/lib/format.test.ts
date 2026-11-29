import { describe, expect, it } from 'vitest';
import { formatBytes, formatDuration, formatNumber, formatRelative } from './format';

describe('format', () => {
  it('uses Turkish thousand separators', () => {
    expect(formatNumber(1000000)).toBe('1.000.000');
  });

  it('formats bytes with binary units', () => {
    expect(formatBytes(512)).toBe('512 B');
    expect(formatBytes(148233110)).toBe('141 MB');
    expect(formatBytes(1536)).toBe('1,5 KB');
  });

  it('formats durations compactly', () => {
    expect(formatDuration(0.4)).toBe('< 1 sn');
    expect(formatDuration(42)).toBe('42 sn');
    expect(formatDuration(137.4)).toBe('2 dk 17 sn');
    expect(formatDuration(120)).toBe('2 dk');
    expect(formatDuration(3720)).toBe('1 sa 2 dk');
  });

  it('formats recent times relative to now', () => {
    const now = new Date('2026-11-29T12:00:00Z');
    expect(formatRelative('2026-11-29T11:59:40Z', now)).toBe('az önce');
    expect(formatRelative('2026-11-29T11:57:00Z', now)).toMatch(/^3 dk\.? önce$/);
  });

  it('moves to the next unit when rounding reaches 1024', () => {
    expect(formatBytes(1_048_570)).toBe('1 MB');
  });
});
