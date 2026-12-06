'use client'

import { Modal } from 'antd'
import { useMessage } from '@/src/components/contexts/messaging'
import { useConfirmModal } from '@/src/hooks'
import { PersonalAccessTokenDto } from '@/src/services/api/wayd.schemas'
import { useRevokePersonalAccessTokenMutation } from '@/src/store/features/user-management/personal-access-tokens-api'

export interface RevokePersonalAccessTokenFormProps {
  token: PersonalAccessTokenDto
  onFormComplete: () => void
  onFormCancel: () => void
}

/** Confirms revoking one of the caller's own personal access tokens. */
const RevokePersonalAccessTokenForm = ({
  token,
  onFormComplete,
  onFormCancel,
}: RevokePersonalAccessTokenFormProps) => {
  const messageApi = useMessage()
  const [revokeToken] = useRevokePersonalAccessTokenMutation()

  // No permission: the endpoint needs only a session, and acts on the caller's own tokens.
  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      await revokeToken(token.id).unwrap()
      messageApi.success(`Token "${token.name}" revoked successfully`)
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage: 'Failed to revoke token',
  })

  return (
    <Modal
      title={`Revoke Token - ${token.name}`}
      open={isOpen}
      onOk={handleOk}
      okText="Revoke"
      okType="danger"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      Are you sure you want to revoke this token? It will no longer work.
    </Modal>
  )
}

export default RevokePersonalAccessTokenForm
