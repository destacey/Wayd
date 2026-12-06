'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useConfirmModal } from '@/src/hooks'
import { useReleaseWorkspaceMutation } from '@/src/store/features/work-management/workspace-api'
import { Flex, Modal, Typography } from 'antd'

const { Text } = Typography

export interface ReleaseWorkspaceFormProps {
  workspaceId: string
  workspaceKey: string
  workspaceName: string
  onFormSave: () => void
  onFormCancel: () => void
}

/** Confirms releasing a synced workspace, and its project's sprints, to Wayd. */
const ReleaseWorkspaceForm = ({
  workspaceId,
  workspaceKey,
  workspaceName,
  onFormSave,
  onFormCancel,
}: ReleaseWorkspaceFormProps) => {
  const messageApi = useMessage()
  const [releaseWorkspace] = useReleaseWorkspaceMutation()

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      const response = await releaseWorkspace(workspaceId)
      if (response.error) throw response.error
      messageApi.success(`Released ${workspaceKey} to Wayd.`)
      return true
    },
    onComplete: onFormSave,
    onCancel: onFormCancel,
    errorMessage: `An unexpected error occurred while releasing ${workspaceKey}.`,
    permission: 'Permissions.Workspaces.Update',
  })

  return (
    <Modal
      title={`Release ${workspaceKey}?`}
      open={isOpen}
      onOk={handleOk}
      okText="Release"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Flex vertical gap="small">
        <Text>
          <Text strong>
            {workspaceKey} - {workspaceName}
          </Text>{' '}
          and the sprints and iterations of its project will belong to Wayd, and
          no connection will sync them. Its key and work items stay as they are.
        </Text>
        <Text type="secondary">
          A connection to the same project can adopt it later, from the
          connection&apos;s Projects list.
        </Text>
      </Flex>
    </Modal>
  )
}

export default ReleaseWorkspaceForm
