'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useDeleteHolidayCalendarMutation } from '@/src/store/features/organization/holiday-calendars-api'
import { useConfirmModal } from '@/src/hooks'
import { Alert, Modal } from 'antd'

export interface DeleteHolidayCalendarFormProps {
  calendar: { id: string; name: string }
  onFormComplete: () => void
  onFormCancel: () => void
}

const DeleteHolidayCalendarForm = ({
  calendar,
  onFormComplete,
  onFormCancel,
}: DeleteHolidayCalendarFormProps) => {
  const messageApi = useMessage()
  const [deleteCalendar] = useDeleteHolidayCalendarMutation()

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      const response = await deleteCalendar(calendar.id)
      if (response.error) throw response.error
      messageApi.success(`Holiday calendar "${calendar.name}" deleted.`)
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage: 'An error occurred while deleting the holiday calendar.',
    permission: 'Permissions.HolidayCalendars.Delete',
  })

  return (
    <Modal
      title="Delete Holiday Calendar"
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
        Are you sure you want to delete <strong>{calendar.name}</strong> and its
        holidays?
      </p>
      <Alert
        type="warning"
        showIcon
        title="This cannot be undone. A calendar a team operating model uses, or the system default, cannot be deleted."
        style={{ marginTop: 12 }}
      />
    </Modal>
  )
}

export default DeleteHolidayCalendarForm
