'use client'

import { useLocalStorageState } from '@/src/hooks'

/**
 * Reads and writes a status filter, remembered per record.
 *
 * The filter is shared by a record's overview and its list sections, so a count
 * on a tile and the list it links to are always the same set — both call this
 * hook with the same key and get the same state.
 *
 * Keep it out of the URL. Sections are addressable and filters are not: a
 * filter is a working preference rather than a place. In the query, every
 * navigation would have to carry it, an empty selection would need a spelling
 * of its own, and `?programStatus=` could land on a section unrelated to
 * programs. Remembered per record, it still survives a refresh and coming back.
 *
 * An empty selection is a real state, distinct from the defaults: it means
 * every status, which is what the filter bar renders with every button lit.
 */
export const useStatusFilter = <TStatus extends string>(
  /** Unique per record and collection, e.g. `portfolio:12:programStatus`. */
  storageKey: string,
  defaults: TStatus[],
) => {
  // Version 1 stored numeric status ids; version 2 drops them for the defaults.
  const [selected, setSelected] = useLocalStorageState<TStatus[]>(
    `wayd-ppm-filter:${storageKey}`,
    defaults,
    { version: 2 },
  )

  return { selected, setSelected }
}

/**
 * The values of a stored selection that are members of `codes`, for a stored filter that has no
 * version to bump. A selection saved as numeric ids keeps nothing, so it falls back to `defaults`
 * rather than to the empty selection, which means every value.
 */
export const keepValidCodes = <T extends string>(
  stored: readonly unknown[],
  codes: Record<string, T>,
  defaults: T[],
): T[] => {
  const valid: readonly unknown[] = Object.values(codes)
  const kept = stored.filter((value): value is T => valid.includes(value))
  return kept.length === 0 && stored.length > 0 ? defaults : kept
}

export default useStatusFilter
