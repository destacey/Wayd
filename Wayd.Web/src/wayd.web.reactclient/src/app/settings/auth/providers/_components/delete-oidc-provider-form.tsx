'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { OidcProviderListItemDto } from '@/src/services/api/wayd.schemas'
import { useDeleteOidcProviderMutation } from '@/src/store/features/user-management/oidc-providers-api'
import { Alert, Flex, Modal, Typography } from 'antd'
import { useState } from 'react'
import { useConfirmModal } from '@/src/hooks'
import { toApiResponseError } from '@/src/utils'

const { Text } = Typography

export interface DeleteOidcProviderFormProps {
  provider: OidcProviderListItemDto
  onFormComplete: () => void
  onFormCancel: () => void
}

/**
 * How many users still sign in through the provider, when the API refused the
 * delete for that reason: its 409 carries a `DeleteOidcProviderResult` rather
 * than problem details, so it has a count and no `detail` to show.
 */
const activeIdentityConflict = (error: unknown): number | undefined => {
  const response = toApiResponseError(error)
  return response?.status === 409 &&
    typeof response.activeIdentityCount === 'number'
    ? response.activeIdentityCount
    : undefined
}

const DeleteOidcProviderForm = ({
  provider,
  onFormComplete,
  onFormCancel,
}: DeleteOidcProviderFormProps) => {
  const messageApi = useMessage()
  const [deleteOidcProvider] = useDeleteOidcProviderMutation()
  const [conflictCount, setConflictCount] = useState<number | null>(null)

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      const response = await deleteOidcProvider(provider.id)
      const activeCount = activeIdentityConflict(response.error)
      if (activeCount !== undefined) {
        setConflictCount(activeCount)
        return false
      }
      if (response.error) throw response.error
      messageApi.success('Identity provider deleted successfully.')
      return true
    },
    onComplete: onFormComplete,
    onCancel: () => {
      setConflictCount(null)
      onFormCancel()
    },
    errorMessage:
      'An unexpected error occurred while deleting the identity provider.',
    permission: 'Permissions.OidcProviders.Delete',
  })

  if (conflictCount !== null) {
    return (
      <Modal
        title="Cannot Delete Identity Provider"
        open={isOpen}
        onOk={() => {
          setConflictCount(null)
          onFormCancel()
        }}
        okText="OK"
        cancelButtonProps={{ style: { display: 'none' } }}
        onCancel={() => {
          setConflictCount(null)
          onFormCancel()
        }}
        keyboard={false}
        destroyOnHidden
      >
        <Text>
          <strong>{conflictCount}</strong>{' '}
          {conflictCount === 1 ? 'user has' : 'users have'} an active identity
          bound to <strong>{provider.displayName}</strong>. Rebind or unlink
          {conflictCount === 1 ? ' them' : ' all affected users'} first, then
          try again.
        </Text>
      </Modal>
    )
  }

  return (
    <Modal
      title="Are you sure you want to delete this identity provider?"
      open={isOpen}
      onOk={handleOk}
      okText="Delete"
      okType="danger"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Flex vertical gap={12}>
        <Text>
          <strong>{provider.displayName}</strong> ({provider.name})
        </Text>
        <Alert
          type="warning"
          showIcon
          title="This cannot be completed if any users have an active identity bound to this provider. Rebind those users first."
        />
      </Flex>
    </Modal>
  )
}

export default DeleteOidcProviderForm
