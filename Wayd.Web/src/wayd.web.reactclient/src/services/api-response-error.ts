// No imports: form-error code in src/utils reads this type without loading
// the transport (api-fetch.ts) and everything it brings in.

/**
 * What the generated functions throw for a response outside 2xx: the
 * response's problem details with its status, so `error.status`,
 * `error.detail` and `error.errors` read the same way whether or not the
 * endpoint documents that status. A body that is not an object (plain text,
 * or none) becomes `detail` when it has any text.
 *
 * It is a plain object rather than an `Error` because RTK Query keeps it in
 * the store, whose serializability check rejects class instances.
 */
export interface ApiResponseError {
  kind: 'api-response'
  status: number
  /** The request path, without the API base URL. */
  url: string
  /** Response headers, names lowercased. */
  headers: Record<string, string>
  detail?: string
  title?: string
  errors?: { [key: string]: string[] }
  [key: string]: unknown
}

/** True for an error a generated function threw for a non-2xx response. */
export const isApiResponseError = (error: unknown): error is ApiResponseError =>
  typeof error === 'object' &&
  error !== null &&
  (error as { kind?: unknown }).kind === 'api-response'
