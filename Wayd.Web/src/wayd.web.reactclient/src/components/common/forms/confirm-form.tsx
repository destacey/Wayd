'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useConfirmModal } from '@/src/hooks'
import { Modal } from 'antd'
import { ReactNode } from 'react'

export interface ConfirmFormProps {
  title: string
  children: ReactNode
  okText: string
  /** Names the way out where "Cancel" could be read as the change itself. */
  cancelText?: string
  danger?: boolean
  /** Wider than the default for a dialog that lists what it changes. */
  width?: number
  /** The change to make on OK; it throws on failure, as an unwrapped mutation does. */
  onConfirm: () => Promise<unknown>
  successMessage: string
  /** The toast for a failure that is not a 400 or 409 with a `detail`. */
  failureMessage: string
  onFormComplete: () => void
  onFormCancel: () => void
}

/**
 * A confirmation for a change that takes no input, such as deleting or
 * deactivating a record. A 400 or 409 shows the server's reason; any other
 * failure shows `failureMessage`.
 */
const ConfirmForm = ({
  title,
  children,
  okText,
  cancelText,
  danger = false,
  width,
  onConfirm,
  successMessage,
  failureMessage,
  onFormComplete,
  onFormCancel,
}: ConfirmFormProps) => {
  const messageApi = useMessage()

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      await onConfirm()
      messageApi.success(successMessage)
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage: failureMessage,
  })

  return (
    <Modal
      title={title}
      open={isOpen}
      onOk={handleOk}
      okText={okText}
      cancelText={cancelText}
      okType={danger ? 'danger' : 'primary'}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
      width={width}
    >
      {children}
    </Modal>
  )
}

export default ConfirmForm
