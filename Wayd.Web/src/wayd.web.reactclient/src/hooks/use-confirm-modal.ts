'use client'

import { useEffect, useRef, useState } from 'react'
import useAuth from '@/src/components/contexts/auth'
import { useMessage } from '@/src/components/contexts/messaging'
import { isLoggedRequestFailure } from '@/src/services/request-failures'
import { formErrorFeedback } from '@/src/utils/problem-details'
import { unwrapSubmitError, withNote } from './submit-step-error'

export { SubmitStepError } from './submit-step-error'

export interface UseConfirmModalOptions {
  /**
   * Called when the user clicks OK. Perform the mutation here and throw what
   * it failed with (`.unwrap()`, or `throw response.error`). Return `true` to
   * close the modal on success, or `false` to keep it open.
   *
   * A thrown 400 or 409 shows its `detail`, and a 422 its messages; anything
   * else shows `errorMessage`. An `onSubmit` making more than one call throws a
   * {@link SubmitStepError} for a failed step, so the toast says which step
   * failed.
   */
  onSubmit: () => Promise<boolean>

  /** Called after a successful submit to notify the parent. */
  onComplete: () => void

  /** Called when the user cancels the modal. */
  onCancel: () => void

  /**
   * The toast for a failure that is not a 400 or 409 with a `detail` or a 422
   * with messages: a 5xx, a network failure, a bug in `onSubmit`.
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
      const { error, fallback, note } = unwrapSubmitError(thrown, errorMessage)
      if (!isLoggedRequestFailure(error)) {
        console.error('handleOk error', error)
      }
      // No fields to mark: a 422 shows its own messages, like a form whose fields it does not name.
      const { message } = formErrorFeedback(error, fallback, { fieldNames: [] })
      messageApi.error(withNote(message, note))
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
