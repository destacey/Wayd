'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useConfirmModal } from '@/src/hooks'
import { Modal } from 'antd'
import { ReactNode } from 'react'

export interface KpiConfirmFormProps {
  title: string
  children: ReactNode
  okText: string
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
 * A confirmation for a KPI or KPI category change that takes no input:
 * closing, reopening or removing a KPI, removing a measurement, or
 * activating, deactivating or deleting a category. A 400 or 409 shows the
 * server's reason; any other failure shows `failureMessage`.
 */
const KpiConfirmForm = ({
  title,
  children,
  okText,
  danger = false,
  width,
  onConfirm,
  successMessage,
  failureMessage,
  onFormComplete,
  onFormCancel,
}: KpiConfirmFormProps) => {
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

export default KpiConfirmForm
