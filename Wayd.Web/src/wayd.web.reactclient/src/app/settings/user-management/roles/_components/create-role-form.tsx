'use client'

import { Alert, Button, Form, Input, Modal, Select } from 'antd'
import { useRef, useState } from 'react'
import { apiErrorMessage } from '@/src/utils'
import { RoleListDto } from '@/src/services/api/wayd.schemas'
import {
  useGetRoleQuery,
  useUpdatePermissionsMutation,
  useUpsertRoleMutation,
} from '@/src/store/features/user-management/roles-api'
import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'

const { Item } = Form
const { TextArea } = Input

export interface CreateRoleFormProps {
  roles: RoleListDto[]
  onFormCreate: (id: string) => void
  onFormCancel: () => void
}

interface CreateRoleFormValues {
  name: string
  description: string
}

const CreateRoleForm = ({
  roles,
  onFormCreate,
  onFormCancel,
}: CreateRoleFormProps) => {
  const [roleIdToCopyPermissions, setRoleIdToCopyPermissions] = useState<
    string | null
  >(null)
  const messageApi = useMessage()

  // currentData, not data: data keeps the previously chosen role's
  // permissions when the newly chosen one fails to load.
  const {
    currentData: roleData,
    isFetching: roleToCopyFetching,
    isError: roleToCopyFailed,
    refetch: refetchRoleToCopy,
  } = useGetRoleQuery(roleIdToCopyPermissions!, {
    skip: !roleIdToCopyPermissions,
  })
  // Until the chosen role's permissions arrive there is nothing to copy.
  const awaitingPermissionsToCopy =
    !!roleIdToCopyPermissions && (roleToCopyFetching || !roleData)
  const createdRoleId = useRef<string | null>(null)

  const [upsertRole] = useUpsertRoleMutation()
  const [updatePermissions] = useUpdatePermissionsMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<CreateRoleFormValues>({
      onSubmit: async (values: CreateRoleFormValues) => {
        const id = await upsertRole({
          name: values.name,
          description: values.description,
        }).unwrap()
        createdRoleId.current = id

        if (roleIdToCopyPermissions && roleData?.permissions) {
          try {
            await updatePermissions({
              roleId: id,
              permissions: roleData.permissions,
            }).unwrap()
          } catch (error) {
            // The role exists, so the dialog closes on it rather than offer
            // a second submit that would create another.
            messageApi.warning(
              `Created the role, but its permissions were not copied. ${apiErrorMessage(error, 'Set them on the role.')}`,
            )
            return true
          }
        }

        messageApi.success('Successfully created Role.')
        return true
      },
      onComplete: () => onFormCreate(createdRoleId.current!),
      onCancel: onFormCancel,
      errorMessage: 'An unexpected error occurred while creating the role.',
      permission: 'Permissions.Roles.Manage',
    })

  return (
    <Modal
      title="Create Role"
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid || awaitingPermissionsToCopy }}
      okText="Create"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Form form={form} size="small" layout="vertical" name="create-role-form">
        <Item label="Name" name="name" rules={[{ required: true }]}>
          <TextArea
            autoSize={{ minRows: 1, maxRows: 4 }}
            showCount
            maxLength={256}
          />
        </Item>

        <Item name="description" label="Description">
          <TextArea
            autoSize={{ minRows: 6, maxRows: 10 }}
            showCount
            maxLength={1024}
          />
        </Item>

        <Item name="isDefault" label="Copy Permissions From">
          {roles && (
            <Select
              allowClear
              showSearch={{
                optionFilterProp: 'children',
                filterOption: (input, option) =>
                  (option?.label ?? '')
                    .toLowerCase()
                    .includes(input.toLowerCase()),
              }}
              placeholder="Select a Role"
              onChange={setRoleIdToCopyPermissions}
              options={
                roles?.map((role) => ({
                  value: role.id,
                  label: role.name,
                })) ?? []
              }
            />
          )}
        </Item>
        {roleToCopyFailed && !roleToCopyFetching && (
          <Alert
            type="error"
            showIcon
            title="Failed to load the permissions to copy."
            action={
              <Button size="small" onClick={() => refetchRoleToCopy()}>
                Retry
              </Button>
            }
          />
        )}
      </Form>
    </Modal>
  )
}

export default CreateRoleForm
