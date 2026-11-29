/** `?page=` from the URL: a positive whole number, anything else is the first page. */
export function parsePage(value: string | null): number {
  if (value === null || !/^\d+$/.test(value)) return 1;
  return Math.max(1, Number(value));
}
