'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useConfirmModal } from '@/src/hooks'
import { AzureDevOpsExistingWorkspaceDto } from '@/src/services/api/wayd.schemas'
import { useTakeOverAzdoWorkspaceMutation } from '@/src/store/features/app-integration/azdo-integration-api'
import { Flex, Modal, Typography } from 'antd'

const { Text } = Typography

export interface TakeOverWorkspaceFormProps {
  connectionId: string
  projectName: string
  existing: AzureDevOpsExistingWorkspaceDto
  onFormSave: () => void
  onFormCancel: () => void
}

/** Confirms taking over a project's Wayd workspace from the connection that synced it before. */
const TakeOverWorkspaceForm = ({
  connectionId,
  projectName,
  existing,
  onFormSave,
  onFormCancel,
}: TakeOverWorkspaceFormProps) => {
  const messageApi = useMessage()
  const [takeOver] = useTakeOverAzdoWorkspaceMutation()

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      const response = await takeOver({
        connectionId,
        workspaceExternalId: existing.workspaceExternalId,
      })
      if (response.error) throw response.error
      messageApi.success(
        `This connection now syncs ${projectName} into ${existing.workspaceKey}.`,
      )
      return true
    },
    onComplete: onFormSave,
    onCancel: onFormCancel,
    errorMessage: `An unexpected error occurred while taking over ${projectName}.`,
    permission: 'Permissions.Connections.Update',
  })

  const heldBy = existing.heldBy

  return (
    <Modal
      title={`Take over ${projectName}?`}
      open={isOpen}
      onOk={handleOk}
      okText="Take Over"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Flex vertical gap="small">
        <Text>
          This connection will sync the project into the existing workspace{' '}
          <Text strong>
            {existing.workspaceKey} - {existing.workspaceName}
          </Text>
          . Its key and work items stay as they are, and the next sync picks up
          where the previous connection stopped.
        </Text>
        {heldBy ? (
          <Text>
            The workspace is removed from <Text strong>{heldBy.name}</Text>
            {heldBy.isDeleted
              ? ' (a deleted connection)'
              : ', which stops syncing it,'}{' '}
            and from any other connection that still lists it.
          </Text>
        ) : (
          <Text type="secondary">No other connection holds it now.</Text>
        )}
      </Flex>
    </Modal>
  )
}

export default TakeOverWorkspaceForm
