/**
 * A local day (and time of day) from a date-range filter as the UTC moment the server compares with.
 * `endOfMinute` makes an end bound include its whole minute. Undefined while no day is set.
 */
export function localToUtcIso(day: string, time: string, endOfMinute: boolean): string | undefined {
  if (!day) return undefined;
  const d = new Date(`${day}T${time || (endOfMinute ? "23:59" : "00:00")}:00`);
  if (Number.isNaN(d.getTime())) return undefined;
  if (endOfMinute) d.setSeconds(59, 999);
  return d.toISOString();
}

/** The `from` / `to` UTC bounds of the `dateRange` filter `id` (see AdvancedTableFilters), from its state. */
export function dateRangeToUtc(
  state: Record<string, string>,
  id: string,
): { fromUtc: string | undefined; toUtc: string | undefined } {
  const from = state[`${id}:from`] ?? "";
  const to = state[`${id}:to`] ?? "";
  return {
    fromUtc: localToUtcIso(from, state[`${id}:fromTime`] ?? "", false),
    // With only a start day the range is that one day.
    toUtc: localToUtcIso(to || from, state[`${id}:toTime`] ?? "", true),
  };
}
