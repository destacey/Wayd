'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useConfirmModal } from '@/src/hooks'
import { IncidentSeveritySetDto } from '@/src/services/api/wayd.schemas'
import { useDeleteIncidentSeveritySetMutation } from '@/src/store/features/product-management/incident-severity-sets-api'
import { Modal, Typography } from 'antd'

const { Paragraph, Text } = Typography

export interface DeleteIncidentSeveritySetFormProps {
  set: IncidentSeveritySetDto
  onFormComplete: () => void
  onFormCancel: () => void
}

/**
 * Confirms deleting a severity set.
 *
 * The API refuses a set whose levels an incident still uses, so its reason is
 * shown rather than the button being withheld: the page does not load which
 * levels are in use.
 */
const DeleteIncidentSeveritySetForm = ({
  set,
  onFormComplete,
  onFormCancel,
}: DeleteIncidentSeveritySetFormProps) => {
  const messageApi = useMessage()

  const [deleteSet] = useDeleteIncidentSeveritySetMutation()

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      await deleteSet(set.id).unwrap()
      messageApi.success('Severity set deleted.')
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage:
      'An error occurred while deleting the severity set. Please try again.',
    permission: 'Permissions.IncidentSeveritySets.Delete',
  })

  return (
    <Modal
      title="Delete Severity Set"
      open={isOpen}
      onOk={handleOk}
      okText="Delete"
      okType="danger"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false} // disable esc key to close modal
      destroyOnHidden
    >
      <Paragraph>
        Delete severity set <Text strong>{set.name}</Text>?
      </Paragraph>
      <Paragraph type="secondary" style={{ marginBottom: 0 }}>
        Deactivate it instead to keep it.
      </Paragraph>
    </Modal>
  )
}

export default DeleteIncidentSeveritySetForm
