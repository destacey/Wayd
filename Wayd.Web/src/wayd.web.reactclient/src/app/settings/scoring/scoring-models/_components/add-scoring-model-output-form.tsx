'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { ScoringModelOutputRequest } from '@/src/services/api/wayd.schemas'
import { useAddScoringModelOutputMutation } from '@/src/store/features/scoring/scoring-models-api'
import { Checkbox, Form, Input, Modal, Typography } from 'antd'
import { useModalForm } from '@/src/hooks'

const { TextArea } = Input
const { Item } = Form
const { Text } = Typography

export interface AddScoringModelOutputFormProps {
  versionId: string
  availableTokens: string[]
  initialValues?: Partial<AddScoringModelOutputFormValues>
  onFormComplete: () => void
  onFormCancel: () => void
}

interface AddScoringModelOutputFormValues {
  name: string
  token: string
  formula: string
  isPrimary: boolean
}

const mapToRequestValues = (
  values: AddScoringModelOutputFormValues,
): ScoringModelOutputRequest => {
  return {
    name: values.name,
    token: values.token,
    formula: values.formula,
    isPrimary: values.isPrimary ?? false,
  } as ScoringModelOutputRequest
}

const AddScoringModelOutputForm = ({
  versionId,
  availableTokens,
  initialValues,
  onFormComplete,
  onFormCancel,
}: AddScoringModelOutputFormProps) => {
  const messageApi = useMessage()

  const [addScoringModelOutput] = useAddScoringModelOutputMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<AddScoringModelOutputFormValues>({
      onSubmit: async (values: AddScoringModelOutputFormValues) => {
        const request = mapToRequestValues(values)
        const response = await addScoringModelOutput({
          versionId,
          ...request,
        })
        if (response.error) throw response.error
        messageApi.success('Output added successfully.')
        return true
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage:
        'An error occurred while adding the output. Please try again.',
      permission: 'Permissions.ScoringModels.Update',
    })

  return (
    <Modal
      title="Add Output"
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
        name="add-scoring-model-output-form"
        initialValues={{ isPrimary: false, ...initialValues }}
      >
        <Item
          label="Name"
          name="name"
          rules={[
            { required: true, message: 'Name is required' },
            { max: 128 },
          ]}
        >
          <Input showCount maxLength={128} />
        </Item>
        <Item
          label="Token"
          name="token"
          tooltip="The short identifier later output formulas can reference (e.g., CoD)."
          rules={[
            { required: true, message: 'Token is required' },
            { max: 32 },
            {
              pattern: /^[A-Za-z_][A-Za-z0-9_]*$/,
              message:
                'Tokens must start with a letter or underscore and contain only letters, digits, or underscores.',
            },
          ]}
        >
          <Input maxLength={32} />
        </Item>
        <Item
          label="Formula"
          name="formula"
          tooltip="An arithmetic expression over criterion tokens and earlier output tokens (e.g., (BV + TC + RR) / JS)."
          rules={[
            { required: true, message: 'Formula is required' },
            { max: 1000 },
          ]}
          extra={
            availableTokens.length > 0 ? (
              <Text type="secondary">
                Available tokens: {availableTokens.join(', ')}
              </Text>
            ) : undefined
          }
        >
          <TextArea autoSize={{ minRows: 2, maxRows: 4 }} maxLength={1000} />
        </Item>
        <Item name="isPrimary" valuePropName="checked">
          <Checkbox>Primary score (the model&apos;s ranking value)</Checkbox>
        </Item>
      </Form>
    </Modal>
  )
}

export default AddScoringModelOutputForm
