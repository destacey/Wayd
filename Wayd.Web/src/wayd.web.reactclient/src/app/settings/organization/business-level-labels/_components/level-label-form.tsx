'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import { BusinessOrganizationLevelLabelDto } from '@/src/services/api/wayd.schemas'
import {
  useCreateBusinessOrganizationLevelLabelMutation,
  useUpdateBusinessOrganizationLevelLabelMutation,
} from '@/src/store/features/organizations/business-organizations-api'
import { Form, Input, Modal } from 'antd'
import { useEffect } from 'react'

const { Item } = Form
const { TextArea } = Input

export interface LevelLabelFormProps {
  /** The label to edit, or none to add one to the end of the list. */
  label?: BusinessOrganizationLevelLabelDto
  onFormComplete: () => void
  onFormCancel: () => void
}

interface LevelLabelFormValues {
  name: string
  description?: string
}

/** Adds a level label, or renames and re-describes one. */
const LevelLabelForm = ({
  label,
  onFormComplete,
  onFormCancel,
}: LevelLabelFormProps) => {
  const messageApi = useMessage()
  const isEdit = label !== undefined
  const action = isEdit ? 'updating' : 'adding'

  const [createLabel] = useCreateBusinessOrganizationLevelLabelMutation()
  const [updateLabel] = useUpdateBusinessOrganizationLevelLabelMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<LevelLabelFormValues>({
      onSubmit: async (values) => {
        const request = {
          name: values.name.trim(),
          description: values.description?.trim() || undefined,
        }
        if (label) {
          await updateLabel({ id: label.id, request }).unwrap()
          messageApi.success('Label updated.')
        } else {
          await createLabel(request).unwrap()
          messageApi.success('Label added.')
        }
        return true
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage: `An error occurred while ${action} the label. Please try again.`,
      permission: 'Permissions.BusinessOrganizations.Manage',
    })

  useEffect(() => {
    if (label) {
      form.setFieldsValue({
        name: label.name,
        description: label.description ?? undefined,
      })
    }
  }, [label, form])

  return (
    <Modal
      title={isEdit ? 'Edit Level Label' : 'Add Level Label'}
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText={isEdit ? 'Save' : 'Add'}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Form form={form} size="small" layout="vertical" name="level-label-form">
        <Item
          label="Name"
          name="name"
          rules={[{ required: true, message: 'Name is required' }, { max: 64 }]}
          extra={
            isEdit
              ? 'Every organization with this label shows the new name.'
              : undefined
          }
        >
          <Input showCount maxLength={64} />
        </Item>
        <Item label="Description" name="description" rules={[{ max: 512 }]}>
          <TextArea
            autoSize={{ minRows: 2, maxRows: 6 }}
            showCount
            maxLength={512}
          />
        </Item>
      </Form>
    </Modal>
  )
}

export default LevelLabelForm
