'use client'

import { Modal } from 'antd'
import { useMessage } from '@/src/components/contexts/messaging'
import { useConfirmModal } from '@/src/hooks'
import {
  ExternalIdentityMappingDto,
  IdentityMappingAction,
} from '@/src/services/api/wayd.schemas'
import { useUpdateConnectionIdentityMutation } from '@/src/store/features/app-integration/connections-api'

export interface ClearIdentityDecisionFormProps {
  connectionId: string
  mapping: ExternalIdentityMappingDto
  onFormComplete: () => void
  onFormCancel: () => void
}

/** The name an identity is shown by: some connectors report no address. */
export const identityName = (mapping: ExternalIdentityMappingDto): string =>
  mapping.displayName ?? mapping.handle ?? mapping.externalId

/**
 * Confirms clearing an admin's decision on an identity: a manual mapping or an
 * ignore. Once cleared, the next sync may match the identity again.
 */
const ClearIdentityDecisionForm = ({
  connectionId,
  mapping,
  onFormComplete,
  onFormCancel,
}: ClearIdentityDecisionFormProps) => {
  const messageApi = useMessage()
  const [updateIdentity] = useUpdateConnectionIdentityMutation()
  const name = identityName(mapping)

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      await updateIdentity({
        connectionId,
        mappingId: mapping.id,
        action: IdentityMappingAction.Clear,
      }).unwrap()
      messageApi.success(`Cleared the decision for ${name}.`)
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage: 'An error occurred while clearing the decision.',
    // The endpoint requires Connections.Update.
    permission: 'Permissions.Connections.Update',
  })

  return (
    <Modal
      title="Clear Decision"
      open={isOpen}
      onOk={handleOk}
      okText="Clear"
      okButtonProps={{ danger: true }}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      {mapping.status === 'Ignored'
        ? `Stop ignoring ${name}? The next sync may match it to an employee by email.`
        : `Remove the mapping of ${name} to ${mapping.employeeName ?? 'its employee'}? The next sync may match it again by email.`}
    </Modal>
  )
}

export default ClearIdentityDecisionForm
