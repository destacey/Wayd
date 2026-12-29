import type { QueryStatus } from '@reduxjs/toolkit/query'

/** The parts of a cached query result that say what it holds and whether a request for it is running. */
interface CachedLoad<T> {
  data?: T
  status: `${QueryStatus}`
}

/** A cached list, the count cached beside it, and how to bring either in line with the other. */
export interface CountedList {
  list: CachedLoad<unknown[]>
  count: CachedLoad<number>
  /** The list is newer: its length replaces the count. */
  setCount: (count: number) => void
  /** The count is newer: the list is dropped, or read again if on screen. */
  reloadList: () => void
}

/**
 * Keeps cached lists and the counts cached beside them in step, each pair under
 * a key such as a team id. Of two figures that differ, the one requested later
 * wins, not the one that arrived later: a slow response holds figures from when
 * it was requested.
 *
 * Requests are numbered here because RTK Query's `startedTimeStamp` cannot
 * order them: a failed request moves it while the older data stays cached, and
 * the system clock can go back.
 */
export const createCountSync = () => {
  let requests = 0
  /** The number of the request that each cached list and count came from. */
  const listRequests = new Map<string, number>()
  const countRequests = new Map<string, number>()

  const reconcile = (
    key: string,
    { list, count, setCount, reloadList }: CountedList,
  ): void => {
    // A running request reconciles when it arrives, and would overwrite a
    // figure written now.
    if (list.status === 'pending' || count.status === 'pending') return
    if (!list.data || count.data === list.data.length) return

    if (count.data === undefined) {
      if (list.status === 'fulfilled') setCount(list.data.length)
    } else if ((listRequests.get(key) ?? 0) > (countRequests.get(key) ?? 0)) {
      setCount(list.data.length)
    } else {
      reloadList()
    }
  }

  return {
    /** Call as a list's request starts; `read` gives the pair as cached once `loaded` settles. */
    listRequested: (
      key: string,
      loaded: Promise<unknown>,
      read: () => CountedList,
    ): Promise<void> => {
      const request = ++requests
      return loaded.then(
        () => {
          listRequests.set(key, request)
          reconcile(key, read())
        },
        // Reconciling here could reload the list, fail again, and never stop.
        () => undefined,
      )
    },
    /** Call as a count's request starts; `read` gives the pair as cached once `loaded` settles. */
    countRequested: (
      key: string,
      loaded: Promise<unknown>,
      read: () => CountedList,
    ): Promise<void> => {
      const request = ++requests
      return loaded.then(
        () => {
          countRequests.set(key, request)
          reconcile(key, read())
        },
        // A list that arrived while this ran was left for it to settle.
        () => reconcile(key, read()),
      )
    },
  }
}
