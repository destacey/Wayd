'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useConfirmModal } from '@/src/hooks'
import { useDeleteScoringModelVersionMutation } from '@/src/store/features/scoring/scoring-models-api'
import { Modal } from 'antd'

export interface DeleteScoringModelVersionFormProps {
  scoringModelId: string
  scoringModelName: string
  versionId: string
  version: number
  onFormComplete: () => void
  onFormCancel: () => void
}

/** Deletes a scoring model's draft version, leaving its other versions in place. */
const DeleteScoringModelVersionForm = ({
  scoringModelId,
  scoringModelName,
  versionId,
  version,
  onFormComplete,
  onFormCancel,
}: DeleteScoringModelVersionFormProps) => {
  const messageApi = useMessage()

  const [deleteVersion] = useDeleteScoringModelVersionMutation()

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      const response = await deleteVersion({
        id: scoringModelId,
        versionId,
      })
      if (response.error) throw response.error
      messageApi.success(`Deleted version ${version}.`)
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage: 'An unexpected error occurred while deleting the version.',
    permission: 'Permissions.ScoringModels.Update',
  })

  return (
    <Modal
      title={`Are you sure you want to delete version ${version}?`}
      open={isOpen}
      onOk={handleOk}
      okText="Delete"
      okType="danger"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      The draft of {scoringModelName} and its changes are removed. The
      model&apos;s other versions are unchanged.
    </Modal>
  )
}

export default DeleteScoringModelVersionForm
