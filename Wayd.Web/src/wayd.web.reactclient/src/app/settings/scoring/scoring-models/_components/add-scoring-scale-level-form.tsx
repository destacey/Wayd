'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { ScoringScaleLevelRequest } from '@/src/services/api/wayd.schemas'
import { useAddScoringScaleLevelMutation } from '@/src/store/features/scoring/scoring-models-api'
import { Form, Input, InputNumber, Modal } from 'antd'
import { useModalForm } from '@/src/hooks'

const { Item } = Form

export interface AddScoringScaleLevelFormProps {
  versionId: string
  scaleId: string
  onFormComplete: () => void
  onFormCancel: () => void
}

interface AddScoringScaleLevelFormValues {
  label: string
  value: number
}

const AddScoringScaleLevelForm = ({
  versionId,
  scaleId,
  onFormComplete,
  onFormCancel,
}: AddScoringScaleLevelFormProps) => {
  const messageApi = useMessage()

  const [addScoringScaleLevel] = useAddScoringScaleLevelMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<AddScoringScaleLevelFormValues>({
      onSubmit: async (values: AddScoringScaleLevelFormValues) => {
        const response = await addScoringScaleLevel({
          versionId,
          scaleId,
          label: values.label,
          value: values.value,
        } as {
          versionId: string
          scaleId: string
        } & ScoringScaleLevelRequest)
        if (response.error) throw response.error
        messageApi.success('Rating level added successfully.')
        return true
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage:
        'An error occurred while adding the rating level. Please try again.',
      permission: 'Permissions.ScoringModels.Update',
    })

  return (
    <Modal
      title="Add Rating Level"
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText="Add"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Form
        form={form}
        size="small"
        layout="vertical"
        name="add-scoring-scale-level-form"
      >
        <Item
          label="Label"
          name="label"
          rules={[
            { required: true, message: 'Label is required' },
            { max: 64 },
          ]}
        >
          <Input showCount maxLength={64} />
        </Item>
        <Item
          label="Value"
          name="value"
          rules={[{ required: true, message: 'Value is required' }]}
        >
          <InputNumber style={{ width: '100%' }} />
        </Item>
      </Form>
    </Modal>
  )
}

export default AddScoringScaleLevelForm
