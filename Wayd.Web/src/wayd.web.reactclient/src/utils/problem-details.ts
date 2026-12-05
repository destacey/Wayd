import { FieldData, NamePath } from '@rc-component/form/lib/interface'
import {
  isApiResponseError,
  type ApiResponseError,
} from '@/src/services/api-response-error'

export interface ApiError {
  status?: number
  detail?: string
  errors?: { [key: string]: string[] }
  supportMessage?: string
  [key: string]: unknown
}

export const isApiError = (error: unknown): error is ApiError =>
  typeof error === 'object' &&
  error !== null &&
  ('status' in error || 'detail' in error || 'errors' in error)

/**
 * Reads any error a client call can throw as an {@link ApiError}. A failed
 * response arrives as its problem details with its status (an
 * `ApiResponseError`), whatever the status and whether or not the endpoint
 * documents it. Anything that is not an error response reads as `{}`.
 */
export const toApiError = (error: unknown): ApiError =>
  isApiError(error) ? error : {}

/**
 * The `detail` of a failed call, whether the error is the problem details
 * itself or an RTK Query error carrying them in `data`; undefined when it has
 * none.
 */
export const errorDetail = (error: unknown): string | undefined =>
  toApiError(error).detail ||
  toApiError((error as { data?: unknown } | null)?.data).detail ||
  undefined

const normalizeName = (raw: string) => {
  const trimmed = (raw ?? '').trim()
  if (!trimmed) return trimmed
  return trimmed.charAt(0).toLowerCase() + trimmed.slice(1)
}

const normalizeDottedName = (raw: string) => {
  const trimmed = (raw ?? '').trim()
  if (!trimmed) return trimmed
  return trimmed
    .split('.')
    .filter(Boolean)
    .map((segment) =>
      segment ? segment.charAt(0).toLowerCase() + segment.slice(1) : segment,
    )
    .join('.')
}

const stripJsonPathPrefix = (key: string) => key.replace(/^\$\.?/, '')

const lastPathSegment = (key: string) => {
  const normalized = stripJsonPathPrefix(key)
  const segment = normalized.split('.').filter(Boolean).pop() ?? key
  return segment.replace(/\[.*\]$/, '')
}

export interface ToFormErrorsOptions {
  /**
   * Places an error on a field whose name differs from the request property,
   * such as a range picker holding both `start` and `end`. Receives the
   * camel-cased dotted key (`start`, `iterations[0].end`); return the field's
   * name path, or `undefined` to fall back to the default name guesses.
   */
  fieldFor?: (key: string) => NamePath | undefined
}

/**
 * Turns a problem details `errors` object into antd form field errors. Each key
 * is offered under several spellings, since the server's casing and path
 * syntax rarely match the form's field names exactly; names no field has are
 * ignored by the form.
 */
const toFormErrors = (
  problemDetails: {
    [property: string]: string[] | string
  },
  options?: ToFormErrorsOptions,
): FieldData[] => {
  if (!problemDetails) return []

  const fields = new Map<string, { name: NamePath; errors: string[] }>()

  const add = (name: NamePath, errors: string[]) => {
    const id = JSON.stringify(name)
    const existing = fields.get(id)
    if (!existing) {
      fields.set(id, { name, errors: [...errors] })
      return
    }
    for (const message of errors) {
      if (!existing.errors.includes(message)) {
        existing.errors.push(message)
      }
    }
  }

  for (const key of Object.keys(problemDetails)) {
    const rawErrors = problemDetails[key]
    const errors = Array.isArray(rawErrors) ? rawErrors : [rawErrors]

    const normalizedKey = stripJsonPathPrefix(key)
    const mapped = options?.fieldFor?.(normalizeDottedName(normalizedKey))
    if (mapped !== undefined) {
      add(mapped, errors)
      continue
    }

    const candidates = [
      key,
      normalizedKey,
      lastPathSegment(key),
      normalizeName(key),
      normalizeName(normalizedKey),
      normalizeName(lastPathSegment(key)),
      normalizeDottedName(key),
      normalizeDottedName(normalizedKey),
    ].filter(Boolean)

    for (const candidate of candidates) add(candidate, errors)
  }

  return Array.from(fields.values())
}

/**
 * The errors for a form whose values live in component state rather than antd
 * form fields, by the name `fieldFor` gives each key (receiving the same
 * camel-cased dotted key as {@link ToFormErrorsOptions.fieldFor}). Keys it
 * does not map are left out.
 */
export const errorsByField = (
  problemDetails: { [property: string]: string[] | string },
  fieldFor: (key: string) => string | undefined,
): Record<string, string[]> => {
  const fields: Record<string, string[]> = {}
  for (const [key, rawErrors] of Object.entries(problemDetails ?? {})) {
    const name = fieldFor(normalizeDottedName(stripJsonPathPrefix(key)))
    if (name === undefined) continue
    const errors = Array.isArray(rawErrors) ? rawErrors : [rawErrors]
    fields[name] = [...new Set([...(fields[name] ?? []), ...errors])]
  }
  return fields
}

/**
 * A {@link ToFormErrorsOptions.fieldFor} for a form whose range picker sends
 * two request properties: shows both properties' errors on the picker.
 */
export const rangeErrorsOn =
  (field: string, startKey = 'start', endKey = 'end') =>
  (key: string): NamePath | undefined =>
    key === startKey || key === endKey ? field : undefined

/**
 * The failed response an error carries: the error itself when a generated
 * function threw it, or its `data` when a slice wrapped it with `toHttpError`.
 * Undefined for anything that is not a response, such as a network failure or
 * a bug in the calling code.
 */
export const toApiResponseError = (
  error: unknown,
): ApiResponseError | undefined => {
  if (isApiResponseError(error)) return error
  const data = (error as { data?: unknown } | null)?.data
  return isApiResponseError(data) ? data : undefined
}

/** The toast for a submit whose 422 has been put on the form's fields. */
export const VALIDATION_FAILED_MESSAGE =
  'Correct the validation error(s) to continue.'

/**
 * Statuses whose `detail` the API writes for the person acting: a broken
 * business rule (400) or a conflict with the record's current state (409),
 * each the rule's own sentence ("The end date must be after the start date").
 */
const USER_FACING_STATUSES = new Set([400, 409])

/**
 * The message to show for a failed action: the `detail` of a 400 or 409 (see
 * {@link USER_FACING_STATUSES}); otherwise `fallback`. Other statuses keep the
 * fallback because their `detail` is not written for the user (a 404, a 500)
 * or belongs on fields (a 422).
 */
export const apiErrorMessage = (error: unknown, fallback: string): string => {
  const response = toApiResponseError(error)
  return response?.detail && USER_FACING_STATUSES.has(response.status)
    ? response.detail
    : fallback
}

/** What a form shows for a failed submit: see {@link formErrorFeedback}. */
export interface FormErrorFeedback {
  /** Errors for `form.setFields`; empty unless the API rejected fields. */
  fields: FieldData[]
  /** The toast to show. */
  message: string
}

export interface FormErrorFeedbackOptions extends ToFormErrorsOptions {
  /**
   * The names of the fields the form has, as
   * `form.getFieldsError().map((field) => field.name)` gives them. When
   * given, only errors for these fields are returned, and a 422 naming none
   * of them shows its own messages instead of asking the user to correct
   * fields nothing marks.
   */
  fieldNames?: NamePath[]
}

const namePathKey = (name: NamePath): string =>
  JSON.stringify(Array.isArray(name) ? name : [name])

/**
 * What a form shows for a failed submit. A 422 naming fields marks those
 * fields (through {@link toFormErrors}, so `fieldFor` places a field named
 * differently from its request property) with a short toast; anything else
 * is a toast of {@link apiErrorMessage}.
 *
 * `useModalForm` applies this itself; a form outside it calls this from its
 * own catch.
 */
export const formErrorFeedback = (
  error: unknown,
  fallback: string,
  options?: FormErrorFeedbackOptions,
): FormErrorFeedback => {
  const response = toApiResponseError(error)
  const errors = response?.status === 422 ? response.errors : undefined
  if (!errors || Object.keys(errors).length === 0) {
    return { fields: [], message: apiErrorMessage(error, fallback) }
  }

  let fields = toFormErrors(errors, options)
  if (options?.fieldNames) {
    const known = new Set(options.fieldNames.map(namePathKey))
    fields = fields.filter((field) => known.has(namePathKey(field.name)))
  }
  if (fields.length > 0) return { fields, message: VALIDATION_FAILED_MESSAGE }

  const messages = [...new Set(Object.values(errors).flat())]
  return { fields: [], message: messages.join(' ') || fallback }
}

export default toFormErrors
