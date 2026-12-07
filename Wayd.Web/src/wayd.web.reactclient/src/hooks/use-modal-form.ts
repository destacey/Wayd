'use client'

import { useEffect, useRef, useState } from 'react'
import { Form } from 'antd'
import type { FormInstance } from 'antd'
import useAuth from '@/src/components/contexts/auth'
import { useMessage } from '@/src/components/contexts/messaging'
import { isLoggedRequestFailure } from '@/src/services/request-failures'
import {
  formErrorFeedback,
  type ToFormErrorsOptions,
} from '@/src/utils/problem-details'
import { unwrapSubmitError, withNote } from './submit-step-error'

export interface UseModalFormOptions<TValues> {
  /**
   * Called when the user clicks OK and client-side form validation passes.
   * Perform the API mutation here and throw what it failed with
   * (`.unwrap()`, or `throw response.error`). Return `true` to close the
   * modal on success, or `false` to keep it open.
   *
   * A thrown 422 marks the fields it names (or, naming none of the form's
   * fields, shows its messages) and a thrown 400 or 409 shows its `detail`;
   * anything else shows `errorMessage`. An `onSubmit` making more than one
   * call throws a `SubmitStepError` for a failed step, so the toast says
   * which step failed. The form instance is passed as the second argument
   * for a form that has more to set.
   */
  onSubmit: (values: TValues, form: FormInstance<TValues>) => Promise<boolean>

  /** Called after a successful submit to notify the parent. */
  onComplete: () => void

  /** Called when the user cancels the modal. */
  onCancel: () => void

  /**
   * The toast for a failure that is neither a 422 nor a 400 or 409 with a
   * `detail`: a 5xx, a network failure, a bug in `onSubmit`.
   */
  errorMessage?: string

  /**
   * Places a 422's error on a field named differently from its request
   * property, such as a range picker; see `toFormErrors`.
   */
  fieldFor?: ToFormErrorsOptions['fieldFor']

  /**
   * Optional permission claim string (e.g. `'Permissions.Roadmaps.Create'`).
   * When provided, the hook checks the claim via `useAuth().hasPermissionClaim()`.
   * If denied, `onCancel` is called immediately and an error toast is shown —
   * the modal never becomes visible.
   */
  permission?: string
}

export interface UseModalFormReturn<TValues> {
  form: FormInstance<TValues>
  /** Whether the modal should be open. Use on `<Modal open={isOpen}>`. */
  isOpen: boolean
  isValid: boolean
  isSaving: boolean
  handleOk: () => Promise<void>
  handleCancel: () => void
}

/**
 * Whether a validation rejected only because a newer one started, which says
 * nothing about whether the form is valid.
 */
const isOutOfDate = (errorInfo: unknown): boolean =>
  typeof errorInfo === 'object' &&
  errorInfo !== null &&
  (errorInfo as { outOfDate?: unknown }).outOfDate === true

/**
 * Manages boilerplate for Ant Design modal forms: form instance, permission
 * gating, validation state, saving state, and OK/Cancel handlers.
 *
 * Replaces the common pattern of `useState(isOpen)` + `useState(isSaving)` +
 * `useState(isValid)` + `Form.useWatch` + validation `useEffect` + permission
 * check `useEffect` that is repeated across 57+ form components.
 *
 * When `permission` is provided (a claim string like
 * `'Permissions.Roadmaps.Create'`), the hook checks the claim via
 * `useAuth().hasPermissionClaim()`. If denied, `onCancel` is called
 * immediately and an error toast is shown — the modal never becomes visible.
 */
function useModalForm<TValues = Record<string, unknown>>({
  onSubmit,
  onComplete,
  onCancel,
  errorMessage = 'An unexpected error occurred. Please try again.',
  fieldFor,
  permission,
}: UseModalFormOptions<TValues>): UseModalFormReturn<TValues> {
  const [form] = Form.useForm<TValues>()
  const [isValid, setIsValid] = useState(false)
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

  // Validate on every field value change using Form.useWatch.
  // This is the proven Ant Design pattern — useWatch triggers a re-render
  // when any field value changes, and the effect runs validateFields without
  // causing the infinite loop that onFieldsChange + validateFields creates.
  const formValues = Form.useWatch([], form)

  // Only the latest run may set the result, and a run Ant Design rejects as
  // `outOfDate` — another validation started while it was in flight, such as
  // a field's own on-change rule — validates again rather than counting as a
  // failure. Read as one, that rejection left a form whose fields are all
  // optional disabled when it opened, since opening runs this twice: before
  // its fields register and again once they have.
  useEffect(() => {
    let isLatest = true

    const validate = () =>
      form
        .validateFields({ validateOnly: true })
        .then(() => {
          if (isLatest) setIsValid(true)
        })
        .catch((errorInfo: unknown) => {
          if (!isLatest) return
          if (isOutOfDate(errorInfo)) {
            validate()
            return
          }
          setIsValid(false)
        })

    validate()

    return () => {
      isLatest = false
    }
  }, [form, formValues])

  const handleOk = async () => {
    setIsSaving(true)
    try {
      const values = await form.validateFields()
      if (await onSubmit(values, form)) {
        form.resetFields()
        onComplete()
      }
    } catch (errorInfo: unknown) {
      // Ant Design's validateFields rejects with { errorFields: [...] } for
      // normal client-side validation failures — no need to toast for those.
      if (
        errorInfo &&
        typeof errorInfo === 'object' &&
        'errorFields' in errorInfo
      ) {
        return
      }
      const { error, fallback, note } = unwrapSubmitError(
        errorInfo,
        errorMessage,
      )
      if (!isLoggedRequestFailure(error)) {
        console.error('handleOk error', error)
      }
      const { fields, message } = formErrorFeedback(error, fallback, {
        fieldFor,
        fieldNames: form.getFieldsError().map((field) => field.name),
      })
      if (fields.length > 0) form.setFields(fields)
      messageApi.error(withNote(message, note))
    } finally {
      setIsSaving(false)
    }
  }

  const handleCancel = () => {
    form.resetFields()
    onCancel()
  }

  return {
    form,
    isOpen,
    isValid,
    isSaving,
    handleOk,
    handleCancel,
  }
}

export default useModalForm
