'use client'

import { Modal } from 'antd'
import { useMessage } from '@/src/components/contexts/messaging'
import { useConfirmModal } from '@/src/hooks'
import { PersonalAccessTokenDto } from '@/src/services/api/wayd.schemas'
import { useDeletePersonalAccessTokenMutation } from '@/src/store/features/user-management/personal-access-tokens-api'

export interface DeletePersonalAccessTokenFormProps {
  token: PersonalAccessTokenDto
  onFormComplete: () => void
  onFormCancel: () => void
}

/** Confirms permanently deleting one of the caller's own personal access tokens. */
const DeletePersonalAccessTokenForm = ({
  token,
  onFormComplete,
  onFormCancel,
}: DeletePersonalAccessTokenFormProps) => {
  const messageApi = useMessage()
  const [deleteToken] = useDeletePersonalAccessTokenMutation()

  // No permission: the endpoint needs only a session, and acts on the caller's own tokens.
  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      await deleteToken(token.id).unwrap()
      messageApi.success(`Token "${token.name}" deleted successfully`)
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage: 'Failed to delete token',
  })

  return (
    <Modal
      title={`Delete Token - ${token.name}`}
      open={isOpen}
      onOk={handleOk}
      okText="Delete"
      okType="danger"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      Are you sure you want to permanently delete this token? This cannot be
      undone.
    </Modal>
  )
}

export default DeletePersonalAccessTokenForm
