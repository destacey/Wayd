'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import {
  useGetUserRolesQuery,
  useManageUserRolesMutation,
} from '@/src/store/features/user-management/users-api'
import { Modal, Spin, Transfer, TransferProps } from 'antd'
import { useEffect, useState } from 'react'
import type { Key } from 'react'
import { useConfirmModal } from '@/src/hooks'

export interface ManageUserRolesFormProps {
  userId: string
  onFormComplete: () => void
  onFormCancel: () => void
}

interface RecordType {
  key: string
  title: string
}

const ManageUserRolesForm: React.FC<ManageUserRolesFormProps> = ({
  userId,
  onFormComplete,
  onFormCancel,
}) => {
  const [targetKeys, setTargetKeys] = useState<string[]>([])
  const [selectedKeys, setSelectedKeys] = useState<TransferProps['targetKeys']>(
    [],
  )

  const messageApi = useMessage()

  const {
    data: userRolesData,
    isFetching: userRolesFetching,
    error: userRolesError,
  } = useGetUserRolesQuery({
    id: userId,
    includeUnassigned: true,
  })

  const [manageUserRoles] =
    useManageUserRolesMutation()

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      await manageUserRoles({
        userId: userId,
        roleNames: targetKeys,
      }).unwrap()
      messageApi.success('Successfully updated user roles.')
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage:
      'An error occurred while updating user roles. Please try again.',
    permission: 'Permissions.UserRoles.Update',
  })

  const roles = (userRolesData ?? [])
    .map((role) => ({
      key: role.roleName,
      title: role.roleName,
    }))
    .sort((a, b) => (a.title ?? '').localeCompare(b.title ?? '')) as RecordType[]

  // Re-seeded whenever the user's roles arrive or refetch; moves made in
  // between stay local until saved.
  const [seededUserRolesData, setSeededUserRolesData] =
    useState<typeof userRolesData>()
  if (userRolesData !== seededUserRolesData) {
    setSeededUserRolesData(userRolesData)
    setSelectedKeys([])
    if (userRolesData) {
      setTargetKeys(
        userRolesData
          .filter((role) => role.enabled)
          .map((role) => role.roleName)
          .filter((r): r is string => r !== undefined)
          .sort((a, b) => a.localeCompare(b)),
      )
    }
  }

  // A failed reload closes the dialog rather than leave the earlier list to
  // save over whatever the reload was for.
  useEffect(() => {
    if (userRolesError) {
      messageApi.error('Failed to load user roles.')
      onFormCancel()
    }
  }, [userRolesError, onFormCancel, messageApi])

  const onChange = (nextTargetKeys: Key[]) => {
    const keys = nextTargetKeys as string[]
    const sortedTargetKeys = keys.sort((a, b) => {
      const roleA = roles.find((r) => r.title === a)?.title || ''
      const roleB = roles.find((r) => r.title === b)?.title || ''
      return roleA.localeCompare(roleB)
    })

    setTargetKeys(sortedTargetKeys)
  }

  const onSelectChange: TransferProps['onSelectChange'] = (
    sourceSelectedKeys,
    targetSelectedKeys,
  ) => {
    setSelectedKeys([...sourceSelectedKeys, ...targetSelectedKeys])
  }

  return (
    <Modal
      title="Manage User Roles"
      open={isOpen}
      onOk={handleOk}
      okText="Save"
      // Saving sends the whole list, so not one seeded from a stale copy.
      okButtonProps={{ disabled: userRolesFetching || !userRolesData }}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Spin spinning={userRolesFetching} size="large">
        <Transfer
          dataSource={roles || []}
          targetKeys={targetKeys}
          selectedKeys={selectedKeys}
          render={(item) => item.title}
          onChange={onChange}
          onSelectChange={onSelectChange}
          titles={['Available', 'Assigned']}
          styles={{ section: { width: 300, height: 400 } }}
          showSearch
        />
      </Spin>
    </Modal>
  )
}

export default ManageUserRolesForm
