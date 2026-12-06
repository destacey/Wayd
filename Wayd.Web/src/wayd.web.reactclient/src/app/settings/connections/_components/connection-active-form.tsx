'use client'

import { Modal } from 'antd'
import { useMessage } from '@/src/components/contexts/messaging'
import { useConfirmModal } from '@/src/hooks'
import {
  useActivateConnectionMutation,
  useDeactivateConnectionMutation,
} from '@/src/store/features/app-integration/connections-api'

export interface ConnectionActiveFormProps {
  connectionId: string
  connectionName: string
  /** Whether the connection is active now: the dialog offers the opposite. */
  isActive: boolean
  onFormComplete: () => void
  onFormCancel: () => void
}

/** Confirms activating or deactivating a connection before doing it. */
const ConnectionActiveForm = ({
  connectionId,
  connectionName,
  isActive,
  onFormComplete,
  onFormCancel,
}: ConnectionActiveFormProps) => {
  const messageApi = useMessage()
  const [activateConnection] = useActivateConnectionMutation()
  const [deactivateConnection] = useDeactivateConnectionMutation()

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      if (isActive) await deactivateConnection(connectionId).unwrap()
      else await activateConnection(connectionId).unwrap()
      messageApi.success(
        `Connection ${isActive ? 'deactivated' : 'activated'}.`,
      )
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage: `Failed to ${isActive ? 'deactivate' : 'activate'} the connection.`,
    // Both endpoints require Connections.Update.
    permission: 'Permissions.Connections.Update',
  })

  return (
    <Modal
      title={isActive ? 'Deactivate Connection' : 'Activate Connection'}
      open={isOpen}
      onOk={handleOk}
      okText={isActive ? 'Deactivate' : 'Activate'}
      okButtonProps={{ danger: isActive }}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      {isActive
        ? `Deactivate ${connectionName}? An inactive connection is left out of syncs and other automated work until it is activated again.`
        : `Activate ${connectionName}?`}
    </Modal>
  )
}

export default ConnectionActiveForm
