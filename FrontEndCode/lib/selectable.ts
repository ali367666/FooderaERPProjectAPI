/**
 * What a form may offer: passive records are left out, except the one already chosen, so that an
 * existing document keeps showing it. Lists used for filtering and reports stay complete.
 */
export function selectable<T extends { id: number; isActive?: boolean }>(
  list: T[],
  chosen?: number | string | null,
): T[] {
  return list.filter((x) => x.isActive !== false || String(x.id) === String(chosen ?? ""));
}
