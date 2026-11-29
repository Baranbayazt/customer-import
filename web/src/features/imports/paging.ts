/** `?page=` from the URL: a positive whole number, anything else is the first page. */
const MAX_PAGE = 100_000; // far past any real history; beyond it the server rejects the offset

export function parsePage(value: string | null): number {
  if (value === null || !/^\d+$/.test(value)) return 1;
  const page = Number(value);
  return page >= 1 && page <= MAX_PAGE ? page : 1;
}
