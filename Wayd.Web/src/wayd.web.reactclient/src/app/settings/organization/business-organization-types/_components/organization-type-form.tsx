'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import { BusinessOrganizationTypeDto } from '@/src/services/api/wayd.schemas'
import {
  useCreateBusinessOrganizationTypeMutation,
  useUpdateBusinessOrganizationTypeMutation,
} from '@/src/store/features/organizations/business-organizations-api'
import { Form, Input, Modal } from 'antd'
import { useEffect } from 'react'

const { Item } = Form
const { TextArea } = Input

export interface OrganizationTypeFormProps {
  /** The type to edit, or none to add one to the end of the list. */
  organizationType?: BusinessOrganizationTypeDto
  onFormComplete: () => void
  onFormCancel: () => void
}

interface OrganizationTypeFormValues {
  name: string
  description?: string
}

/** Adds an organization type, or renames and re-describes one. */
const OrganizationTypeForm = ({
  organizationType,
  onFormComplete,
  onFormCancel,
}: OrganizationTypeFormProps) => {
  const messageApi = useMessage()
  const isEdit = organizationType !== undefined
  const action = isEdit ? 'updating' : 'adding'

  const [createType] = useCreateBusinessOrganizationTypeMutation()
  const [updateType] = useUpdateBusinessOrganizationTypeMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<OrganizationTypeFormValues>({
      onSubmit: async (values) => {
        const request = {
          name: values.name.trim(),
          description: values.description?.trim() || undefined,
        }
        if (organizationType) {
          await updateType({ id: organizationType.id, request }).unwrap()
          messageApi.success('Type updated.')
        } else {
          await createType(request).unwrap()
          messageApi.success('Type added.')
        }
        return true
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage: `An error occurred while ${action} the type. Please try again.`,
      permission: 'Permissions.BusinessOrganizations.Manage',
    })

  useEffect(() => {
    if (organizationType) {
      form.setFieldsValue({
        name: organizationType.name,
        description: organizationType.description ?? undefined,
      })
    }
  }, [organizationType, form])

  return (
    <Modal
      title={isEdit ? 'Edit Organization Type' : 'Add Organization Type'}
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText={isEdit ? 'Save' : 'Add'}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Form
        form={form}
        size="small"
        layout="vertical"
        name="organization-type-form"
      >
        <Item
          label="Name"
          name="name"
          rules={[{ required: true, message: 'Name is required' }, { max: 64 }]}
          extra={
            isEdit
              ? 'Every organization with this type shows the new name.'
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

export default OrganizationTypeForm
