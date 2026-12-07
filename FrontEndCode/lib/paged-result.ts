/** One page of a server-paged list, with the total of all the pages. */
export type PagedResult<T> = {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
};

/** Reads `{ items, totalCount, page, pageSize }` (any casing) and maps each item with `normalize`, dropping the ones it rejects. */
export function readPagedResult<T>(
  data: unknown,
  normalize: (raw: unknown) => T | null,
  fallbackPage: number,
  fallbackPageSize: number,
): PagedResult<T> {
  const o = (data && typeof data === "object" ? data : {}) as Record<string, unknown>;
  const rawItems = (o.items ?? o.Items ?? []) as unknown[];
  return {
    items: Array.isArray(rawItems) ? rawItems.map(normalize).filter((x): x is T => x !== null) : [],
    totalCount: Number(o.totalCount ?? o.TotalCount ?? 0),
    page: Number(o.page ?? o.Page ?? fallbackPage),
    pageSize: Number(o.pageSize ?? o.PageSize ?? fallbackPageSize),
  };
}
