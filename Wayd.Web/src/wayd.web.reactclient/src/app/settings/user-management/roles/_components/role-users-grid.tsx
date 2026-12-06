'use client'

import {
  WaydGrid,
  caseInsensitiveCompare,
  renderUserLink,
} from '@/src/components/common/wayd-grid'
import { UserDetailsDto } from '@/src/services/api/wayd.schemas'
import { useGetRoleUsersQuery } from '@/src/store/features/user-management/roles-api'
import type { ColumnDef } from '@/src/components/common/wayd-grid-core'
import { FC, useMemo } from 'react'
import { Alert, Button } from 'antd'

export interface RoleUsersGridProps {
  roleId: string
}

const RoleUsersGrid: FC<RoleUsersGridProps> = (props: RoleUsersGridProps) => {
  const {
    data: usersData,
    isLoading,
    isFetching,
    error,
    refetch,
  } = useGetRoleUsersQuery(props.roleId)

  const columns = useMemo<ColumnDef<UserDetailsDto, any>[]>(
    () => [
      {
        id: 'userName',
        accessorKey: 'userName',
        header: 'User Name',
        cell: ({ row }) => renderUserLink(row.original),
      },
      { id: 'firstName', accessorKey: 'firstName', header: 'First Name' },
      { id: 'lastName', accessorKey: 'lastName', header: 'Last Name' },
      {
        id: 'roles',
        accessorFn: (row) =>
          row.roles
            ?.map((r) => r.name)
            .sort(caseInsensitiveCompare)
            .join(', ') ?? '',
        header: 'Roles',
      },
      {
        id: 'isActive',
        accessorKey: 'isActive',
        header: 'Active',
        meta: { columnType: 'yesNo' },
      },
    ],
    [],
  )

  const refresh = async () => {
    refetch()
  }

  // An empty grid would read as a role nobody holds.
  if (error) {
    return (
      <Alert
        type="error"
        showIcon
        title="Failed to load the role's users."
        action={
          <Button size="small" loading={isFetching} onClick={() => refetch()}>
            Retry
          </Button>
        }
      />
    )
  }

  return (
    <WaydGrid
      columns={columns}
      data={usersData ?? []}
      onRefresh={refresh}
      isLoading={isLoading}
      persistStateKey="settings-role-users"
      csvFileName="role-users"
    />
  )
}

export default RoleUsersGrid
