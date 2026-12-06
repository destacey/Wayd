'use client'

import { useEffect, useRef, useState } from 'react'
import useAuth from '@/src/components/contexts/auth'
import { useMessage } from '@/src/components/contexts/messaging'
import { isLoggedRequestFailure } from '@/src/services/request-failures'
import { apiErrorMessage } from '@/src/utils/problem-details'

/**
 * A failed step of an `onSubmit` that makes more than one call, thrown so the
 * toast names that step instead of the modal's `errorMessage`. A 400 or 409
 * still shows its `detail`.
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
const withNote = (message: string, note?: string) => {
  if (!note) return message
  // A server's detail may not end in a full stop.
  const sentence = /[.!?]$/.test(message) ? message : `${message}.`
  return `${sentence} ${note}`
}

export interface UseConfirmModalOptions {
  /**
   * Called when the user clicks OK. Perform the mutation here and throw what
   * it failed with (`.unwrap()`, or `throw response.error`). Return `true` to
   * close the modal on success, or `false` to keep it open.
   *
   * A thrown 400 or 409 shows its `detail`; anything else shows
   * `errorMessage`. An `onSubmit` making more than one call throws a
   * {@link SubmitStepError} for a failed step, so the toast says which step
   * failed.
   */
  onSubmit: () => Promise<boolean>

  /** Called after a successful submit to notify the parent. */
  onComplete: () => void

  /** Called when the user cancels the modal. */
  onCancel: () => void

  /**
   * The toast for a failure that is not a 400 or 409 with a `detail`: a 5xx, a
   * network failure, a bug in `onSubmit`.
   */
  errorMessage?: string

  /**
   * Optional permission claim string (e.g. `'Permissions.Risks.Delete'`).
   * When provided, the hook checks the claim via `useAuth().hasPermissionClaim()`.
   * If denied, `onCancel` is called immediately and an error toast is shown —
   * the modal never becomes visible.
   */
  permission?: string
}

export interface UseConfirmModalReturn {
  /** Whether the modal should be open. Use on `<Modal open={isOpen}>`. */
  isOpen: boolean
  isSaving: boolean
  handleOk: () => Promise<void>
  handleCancel: () => void
}

/**
 * Manages boilerplate for confirmation/delete modals that have no form fields:
 * permission gating, saving state, and OK/Cancel handlers.
 *
 * For modals with Ant Design Form fields, use `useModalForm` instead.
 */
function useConfirmModal({
  onSubmit,
  onComplete,
  onCancel,
  errorMessage = 'An unexpected error occurred. Please try again.',
  permission,
}: UseConfirmModalOptions): UseConfirmModalReturn {
  const [isSaving, setIsSaving] = useState(false)
  const messageApi = useMessage()

  // Permission gate
  const { hasPermissionClaim } = useAuth()
  const permissionAllowed = permission ? hasPermissionClaim(permission) : true
  const permissionDeniedRef = useRef(false)
  const isOpen = permissionAllowed

  useEffect(() => {
    if (!permission || permissionAllowed || permissionDeniedRef.current) return
    permissionDeniedRef.current = true
    messageApi.error('You do not have permission to perform this action.')
    onCancel()
  }, [permission, permissionAllowed, messageApi, onCancel])

  const handleOk = async () => {
    setIsSaving(true)
    try {
      if (await onSubmit()) {
        onComplete()
      }
    } catch (thrown) {
      const step = thrown instanceof SubmitStepError ? thrown : undefined
      const error = step ? step.cause : thrown
      if (!isLoggedRequestFailure(error)) {
        console.error('handleOk error', error)
      }
      messageApi.error(
        withNote(
          apiErrorMessage(error, step?.fallback ?? errorMessage),
          step?.note,
        ),
      )
    } finally {
      setIsSaving(false)
    }
  }

  const handleCancel = () => {
    onCancel()
  }

  return {
    isOpen,
    isSaving,
    handleOk,
    handleCancel,
  }
}

export default useConfirmModal
