'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { TeamMemberRoleDto } from '@/src/services/api/wayd.schemas'
import { useDeleteTeamMemberRoleMutation } from '@/src/store/features/organization/team-member-roles-api'
import { useConfirmModal } from '@/src/hooks'
import { Alert, Modal } from 'antd'

export interface DeleteTeamMemberRoleFormProps {
  role: TeamMemberRoleDto
  onFormComplete: () => void
  onFormCancel: () => void
}

const DeleteTeamMemberRoleForm = ({
  role,
  onFormComplete,
  onFormCancel,
}: DeleteTeamMemberRoleFormProps) => {
  const messageApi = useMessage()
  const [deleteTeamMemberRole] = useDeleteTeamMemberRoleMutation()

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      const response = await deleteTeamMemberRole(role.id)
      if (response.error) throw response.error
      messageApi.success(`Team member role "${role.name}" deleted.`)
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage: 'An error occurred while deleting the team member role.',
    permission: 'Permissions.TeamMemberRoles.Delete',
  })

  return (
    <Modal
      title="Delete Team Member Role"
      open={isOpen}
      onOk={handleOk}
      okText="Delete"
      okType="danger"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <p>
        Are you sure you want to delete <strong>{role.name}</strong>?
      </p>
      <Alert
        type="warning"
        showIcon
        title="This action cannot be undone. Roles currently assigned to team members cannot be deleted."
        style={{ marginTop: 12 }}
      />
    </Modal>
  )
}

export default DeleteTeamMemberRoleForm
