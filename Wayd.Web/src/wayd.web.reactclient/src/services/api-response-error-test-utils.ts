import type { ApiResponseError } from './api-response-error'

/** A response the server refused with the given problem details. */
export const refused = (
  problem: Pick<ApiResponseError, 'status' | 'detail' | 'errors'>,
  url = '/api',
): ApiResponseError => ({
  kind: 'api-response',
  url,
  headers: {},
  ...problem,
})

/**
 * `it.each` rows of `[case, error, toast]` for a failed submit: a 400 and a
 * 409 show their `detail`, and a 500 shows `fallback` rather than server text
 * not written for the user.
 */
export const failedSubmits = (
  fallback: string,
): [string, ApiResponseError, string][] => [
  [
    'a 400 shows its detail',
    refused({ status: 400, detail: 'The rule was broken.' }),
    'The rule was broken.',
  ],
  [
    'a 409 shows its detail',
    refused({ status: 409, detail: 'The record changed.' }),
    'The record changed.',
  ],
  [
    'a 500 shows the fallback',
    refused({ status: 500, detail: 'NullReferenceException' }),
    fallback,
  ],
]
