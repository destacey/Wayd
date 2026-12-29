'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import {
  ApplyIncidentWorkflowActionRequest,
  IncidentDto,
  IncidentWorkflowAction,
} from '@/src/services/api/wayd.schemas'
import { useApplyIncidentWorkflowActionMutation } from '@/src/store/features/product-management/incidents-api'
import { Form, Input, Modal } from 'antd'

const { Item } = Form
const { TextArea } = Input

export interface CancelIncidentFormProps {
  incident: IncidentDto
  onFormComplete: () => void
  onFormCancel: () => void
}

interface CancelIncidentFormValues {
  reason?: string
}

const CancelIncidentForm = ({
  incident,
  onFormComplete,
  onFormCancel,
}: CancelIncidentFormProps) => {
  const messageApi = useMessage()
  const [applyAction] = useApplyIncidentWorkflowActionMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<CancelIncidentFormValues>({
      onSubmit: async (values: CancelIncidentFormValues) => {
        const request: ApplyIncidentWorkflowActionRequest = {
          action: IncidentWorkflowAction.Cancel,
          reason: values.reason,
        }

        await applyAction({
          id: incident.id,
          idOrKey: String(incident.key),
          request,
        }).unwrap()

        messageApi.success('Incident canceled.')
        return true
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage: 'Could not cancel this incident.',
      permission: 'Permissions.Incidents.Update',
    })

  return (
    <Modal
      title="Cancel incident"
      open={isOpen}
      onOk={handleOk}
      onCancel={handleCancel}
      okText="Cancel incident"
      okButtonProps={{ disabled: !isValid, danger: true }}
      confirmLoading={isSaving}
      keyboard={false}
      destroyOnHidden
    >
      <Form form={form} layout="vertical">
        <Item
          name="reason"
          label="Reason (optional)"
          extra="Shown in the incident's activity."
        >
          <TextArea rows={3} maxLength={1024} />
        </Item>
      </Form>
    </Modal>
  )
}

export default CancelIncidentForm
