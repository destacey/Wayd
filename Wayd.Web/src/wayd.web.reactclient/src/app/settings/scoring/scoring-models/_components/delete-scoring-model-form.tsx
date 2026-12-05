'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { ScoringModelDetailsDto } from '@/src/services/api/wayd.schemas'
import { useDeleteScoringModelMutation } from '@/src/store/features/scoring/scoring-models-api'
import { Modal } from 'antd'
import { useConfirmModal } from '@/src/hooks'

export interface DeleteScoringModelFormProps {
  scoringModel: ScoringModelDetailsDto
  onFormComplete: () => void
  onFormCancel: () => void
}

const DeleteScoringModelForm = ({
  scoringModel,
  onFormComplete,
  onFormCancel,
}: DeleteScoringModelFormProps) => {
  const messageApi = useMessage()

  const [deleteScoringModel] = useDeleteScoringModelMutation()

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      const response = await deleteScoringModel(scoringModel.id)
      if (response.error) throw response.error
      messageApi.success('Successfully deleted scoring model.')
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage:
      'An unexpected error occurred while deleting the scoring model.',
    permission: 'Permissions.ScoringModels.Delete',
  })

  return (
    <Modal
      title="Are you sure you want to delete this Scoring Model?"
      open={isOpen}
      onOk={handleOk}
      okText="Delete"
      okType="danger"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      {scoringModel?.key} - {scoringModel?.name}
    </Modal>
  )
}

export default DeleteScoringModelForm
