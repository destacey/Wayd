/**
 * A failed step of an `onSubmit` that makes more than one call, thrown so the
 * toast names that step instead of the modal's `errorMessage`. A 400 or 409
 * still shows its `detail`, and in `useModalForm` a 422 still marks fields.
 */
export class SubmitStepError extends Error {
  /** The toast when the step's error is not a 400 or 409 with a `detail`. */
  readonly fallback: string

  /**
   * A sentence added after the toast, saying what an earlier step already
   * changed and did not undo.
   */
  readonly note?: string

  /**
   * @param error What the step's call failed with, as it would otherwise be
   * thrown.
   */
  constructor(error: unknown, fallback: string, note?: string) {
    super(fallback, { cause: error })
    this.name = 'SubmitStepError'
    this.fallback = fallback
    this.note = note
  }
}

/** Ends `message` as a sentence and adds `note` after it. */
export const withNote = (message: string, note?: string) => {
  if (!note) return message
  // A server's detail may not end in a full stop.
  const sentence = /[.!?]$/.test(message) ? message : `${message}.`
  return `${sentence} ${note}`
}

/**
 * What a submit failed with, read through a {@link SubmitStepError}: the
 * step's own error, the fallback toast for it, and the note to add.
 */
export const unwrapSubmitError = (
  thrown: unknown,
  errorMessage: string,
): { error: unknown; fallback: string; note?: string } =>
  thrown instanceof SubmitStepError
    ? { error: thrown.cause, fallback: thrown.fallback, note: thrown.note }
    : { error: thrown, fallback: errorMessage }
