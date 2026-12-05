import { isPlain } from '@reduxjs/toolkit'
import { toApiResponseError } from '@/src/utils/problem-details'

/**
 * The serializability check's test for a value in the store: plain data, or
 * an `Error`. A query's error is what its call threw (see {@link fromApi}),
 * and a network failure is the `TypeError` fetch rejected with, kept as that
 * object because `isNetworkError` recognises it by identity. Copying it into
 * plain data would turn every offline blip into a logged crash.
 */
export const isSerializableOrError = (value: unknown): boolean =>
  isPlain(value) || value instanceof Error

/**
 * What a `queryFn` returns: RTK Query's `QueryReturnValue` for an endpoint
 * under `fakeBaseQuery()`, whose error is whatever the call threw.
 */
export type ApiQueryResult<T> =
  { data: T; error?: undefined } | { error: unknown; data?: undefined }

/**
 * Runs a generated API call as an RTK Query `queryFn`: its result as `data`,
 * or what it threw as `error` — an `ApiResponseError` for a refused response.
 *
 * It never logs. `apiFetch` already logged the failure at the level its status
 * deserves, and only the caller knows whether a 4xx is a failure at all.
 *
 * A call returning `Promise<void>` (a 204) resolves to `null`, typed `never`
 * so that it fits both a `builder.mutation<null, …>` and a
 * `builder.mutation<void, …>`.
 *
 * ```ts
 * getRoadmap: builder.query<RoadmapDetailsDto, string>({
 *   queryFn: (idOrKey) => fromApi(() => roadmapsGetRoadmap(idOrKey)),
 * }),
 * ```
 */
export const fromApi = async <T>(
  call: () => Promise<T>,
): Promise<ApiQueryResult<[T] extends [void] ? never : T>> => {
  try {
    const data = await call()
    // RTK Query rejects `{ data: undefined }` as an invalid result, so an
    // empty response reads as null, as `apiFetch` reads a 204.
    return { data: (data === undefined ? null : data) as never }
  } catch (error) {
    // RTK Query reads a falsy error as success, with no data.
    return { error: error ?? new Error('The request failed with no error.') }
  }
}

/**
 * A `.catch` for a read whose 404 means the record does not exist rather than
 * a failure: resolves to null, and rethrows anything else.
 *
 * ```ts
 * queryFn: (id) => fromApi(() => widgetsGet(id).catch(nullWhenNotFound)),
 * ```
 */
export const nullWhenNotFound = (error: unknown): null => {
  if (toApiResponseError(error)?.status === 404) return null
  throw error
}

/**
 * Statuses that mean the server refused the request before changing
 * anything: invalid input, a broken rule, no access, a rate limit.
 */
const CLEAN_REFUSALS = new Set([400, 401, 403, 422, 429])

/**
 * An `invalidatesTags` that invalidates unless the server refused the
 * mutation outright (a 400, 401, 403, 422 or 429), which changed nothing, so
 * refetching every tagged query would only cost requests.
 *
 * Every other failure still invalidates, because the cache may be stale: a
 * request that timed out may have been committed, a 404 or 409 means the
 * record changed under the user, and a 5xx says nothing about what was saved.
 *
 * For `invalidatesTags` only: a `providesTags` that gives no tags on failure
 * leaves the failed query out of every later invalidation.
 *
 * ```ts
 * invalidatesTags: unlessRefused((result, arg) => [
 *   { type: QueryTags.Roadmap, id: arg.id },
 * ]),
 * invalidatesTags: unlessRefused([{ type: QueryTags.Roadmap, id: 'LIST' }]),
 * ```
 */
export const unlessRefused =
  <Result, Arg, Tag>(
    tags:
      | readonly Tag[]
      | ((result: Result | undefined, arg: Arg) => readonly Tag[]),
  ) =>
  (result: Result | undefined, error: unknown, arg: Arg): readonly Tag[] => {
    const status = toApiResponseError(error)?.status
    if (status !== undefined && CLEAN_REFUSALS.has(status)) return []
    return typeof tags === 'function' ? tags(result, arg) : tags
  }
