import { describe, expect, it } from 'vitest';
import { parsePage } from './paging';

describe('parsePage', () => {
  it.each([
    [null, 1],
    ['3', 3],
    ['0', 1],
    ['-2', 1],
    ['2.5', 1],
    ['abc', 1],
    ['1e3', 1],
    ['999999999999', 1],
  ])('%s gives page %i', (value, expected) => {
    expect(parsePage(value)).toBe(expected);
  });
});
