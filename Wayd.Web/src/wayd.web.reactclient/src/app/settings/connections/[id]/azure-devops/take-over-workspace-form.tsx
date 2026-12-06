'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useConfirmModal } from '@/src/hooks'
import { AzureDevOpsExistingWorkspaceDto } from '@/src/services/api/wayd.schemas'
import {
  useAdoptAzdoWorkspaceMutation,
  useTakeOverAzdoWorkspaceMutation,
} from '@/src/store/features/app-integration/azdo-integration-api'
import { Flex, Modal, Typography } from 'antd'

const { Text } = Typography

export interface TakeOverWorkspaceFormProps {
  connectionId: string
  projectName: string
  existing: AzureDevOpsExistingWorkspaceDto
  onFormSave: () => void
  onFormCancel: () => void
}

/**
 * Confirms attaching a project's existing Wayd workspace to this connection: taking it over from the connection that
 * synced it before, or adopting it when it was released to Wayd.
 */
const TakeOverWorkspaceForm = ({
  connectionId,
  projectName,
  existing,
  onFormSave,
  onFormCancel,
}: TakeOverWorkspaceFormProps) => {
  const messageApi = useMessage()
  const [takeOver] = useTakeOverAzdoWorkspaceMutation()
  const [adopt] = useAdoptAzdoWorkspaceMutation()
  const adopting = existing.ownership === 'Owned'
  const action = adopting ? 'Adopt' : 'Take Over'

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      const request = {
        connectionId,
        workspaceExternalId: existing.workspaceExternalId,
      }
      const response = adopting ? await adopt(request) : await takeOver(request)
      if (response.error) throw response.error
      messageApi.success(
        `This connection now syncs ${projectName} into ${existing.workspaceKey}.`,
      )
      return true
    },
    onComplete: onFormSave,
    onCancel: onFormCancel,
    errorMessage: `An unexpected error occurred while ${adopting ? 'adopting' : 'taking over'} ${projectName}.`,
    permission: 'Permissions.Connections.Update',
  })

  const heldBy = existing.heldBy

  return (
    <Modal
      title={`${adopting ? 'Adopt' : 'Take over'} ${projectName}?`}
      open={isOpen}
      onOk={handleOk}
      okText={action}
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
          . Its key and work items stay as they are
          {adopting
            ? '.'
            : ', and the next sync picks up where the previous connection stopped.'}
        </Text>
        {adopting ? (
          <Text>
            The workspace was released to Wayd. Adopting it makes it synced
            again, and the next sync adopts the project&apos;s released sprints
            and iterations too.
          </Text>
        ) : heldBy ? (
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
