'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useCreateTeamMemberRoleMutation } from '@/src/store/features/organization/team-member-roles-api'
import { Form, Input, Modal, Switch } from 'antd'
import { useFeatureFlag, useModalForm } from '@/src/hooks'

const { Item } = Form
const { TextArea } = Input

export interface CreateTeamMemberRoleFormProps {
  onFormComplete: () => void
  onFormCancel: () => void
}

interface FormValues {
  name: string
  description?: string
  countsTowardDeliveryCapacity?: boolean
}

const CreateTeamMemberRoleForm = ({
  onFormComplete,
  onFormCancel,
}: CreateTeamMemberRoleFormProps) => {
  const messageApi = useMessage()
  const [createTeamMemberRole] = useCreateTeamMemberRoleMutation()
  const { isEnabled: capacityEnabled } = useFeatureFlag(
    'team-capacity-management',
  )

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<FormValues>({
      onSubmit: async (values) => {
        const response = await createTeamMemberRole({
          name: values.name,
          description: values.description || undefined,
          countsTowardDeliveryCapacity: values.countsTowardDeliveryCapacity,
        })
        if (response.error) throw response.error
        messageApi.success('Team member role created successfully.')
        return true
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage: 'An error occurred while creating the team member role.',
      permission: 'Permissions.TeamMemberRoles.Create',
    })

  return (
    <Modal
      title="Create Team Member Role"
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText="Create"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Form
        form={form}
        size="small"
        layout="vertical"
        name="create-team-member-role-form"
        initialValues={{ countsTowardDeliveryCapacity: true }}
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
        <Item label="Description" name="description" rules={[{ max: 1024 }]}>
          <TextArea showCount maxLength={1024} rows={4} />
        </Item>
        {capacityEnabled && (
          <Item
            label="Counts toward delivery capacity"
            name="countsTowardDeliveryCapacity"
            valuePropName="checked"
            extra="Turn off for a role, such as a manager's, whose time on a team does not burn the team's planned work. The time still counts toward the person's 100%."
          >
            <Switch />
          </Item>
        )}
      </Form>
    </Modal>
  )
}

export default CreateTeamMemberRoleForm
