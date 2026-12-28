import type { QueryStatus } from '@reduxjs/toolkit/query'

/** The parts of a cached query result that say when it was asked for and whether it has arrived. */
interface CachedLoad<T> {
  data?: T
  status: `${QueryStatus}`
  startedTimeStamp?: number
}

/**
 * Brings a cached list and the count cached beside it back in step once either
 * loads. The one asked for later wins, not the one that arrived later: a slow
 * response holds figures from when it was requested. While either is loading
 * nothing happens, because its arrival settles it: a count written over a
 * running request would be replaced by that request's older response.
 */
export const reconcileCount = (
  list: CachedLoad<unknown[]>,
  count: CachedLoad<number>,
  correct: {
    /** The list is newer: its length replaces the count. */
    setCount: (count: number) => void
    /** The count is newer: the list is dropped, or read again if on screen. */
    reloadList: () => void
  },
): void => {
  if (list.status !== 'fulfilled' || !list.data) return
  if (count.status === 'pending') return

  const counted = count.status === 'fulfilled'
  if (counted && count.data === list.data.length) return

  if ((count.startedTimeStamp ?? 0) <= (list.startedTimeStamp ?? 0))
    correct.setCount(list.data.length)
  else if (counted) correct.reloadList()
}
