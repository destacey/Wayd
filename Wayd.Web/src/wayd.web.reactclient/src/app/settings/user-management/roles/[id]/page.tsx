'use client'

import { PageActions } from '@/src/components/common'
import { RecordLayout, RecordSection } from '@/src/components/common/record'
import useAuth from '@/src/components/contexts/auth'
import { authorizePage } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks'
import {
  useGetRoleQuery,
  useGetRoleUsersCountQuery,
} from '@/src/store/features/user-management/roles-api'
import { Button, Result, Tag } from 'antd'
import type { ItemType } from 'antd/es/menu/interface'
import { notFound, useRouter } from 'next/navigation'
import { use, useState } from 'react'
import { toApiResponseError } from '@/src/utils'
import {
  DeleteRoleForm,
  EditRoleForm,
  ManageRoleUsersForm,
  Permissions,
  RoleUsersGrid,
} from '../_components'
import RoleDetailsLoading from './loading'

enum RoleSections {
  Permissions = 'permissions',
  Users = 'users',
}

/** The dialogs this record can open. One value, not one boolean each. */
type DialogId = 'edit' | 'delete' | 'manage-users'

const RoleDetailsPage = (props: { params: Promise<{ id: string }> }) => {
  const { id } = use(props.params)

  const [dialog, setDialog] = useState<DialogId | null>(null)

  const router = useRouter()
  const { hasPermissionClaim } = useAuth()

  const {
    data: role,
    isLoading,
    isFetching,
    error,
    refetch,
  } = useGetRoleQuery(id)

  const { data: userCount } = useGetRoleUsersCountQuery(id)

  useDocumentTitle(role ? `${role.name} - Role Details` : 'Role Details')

  // Admin is seeded and grants everything; editing or deleting it would lock
  // the product's own administrators out.
  const isSystemRole = !!role && role.name === 'Admin'
  const editableRole = !!role && !isSystemRole

  const canUpdateRole =
    hasPermissionClaim('Permissions.Roles.Manage') && editableRole
  const canDeleteRole =
    hasPermissionClaim('Permissions.Roles.Manage') && editableRole
  const canUpdateUserRoles = hasPermissionClaim('Permissions.UserRoles.Update')

  const hasAssignedUsers = userCount !== undefined && userCount > 0

  const actionsMenuItems: ItemType[] = (() => {
    const items: ItemType[] = []

    if (canUpdateRole) {
      items.push({
        key: 'edit',
        label: 'Edit',
        onClick: () => setDialog('edit'),
      })
    }
    if (canDeleteRole) {
      items.push({
        key: 'delete',
        label: 'Delete',
        onClick: () => setDialog('delete'),
        disabled: hasAssignedUsers,
        title: hasAssignedUsers
          ? 'This role is assigned to users and cannot be deleted.'
          : undefined,
      })
    }
    if (canUpdateUserRoles) {
      if (items.length > 0) {
        items.push({ key: 'manage-divider', type: 'divider' })
      }
      items.push({
        key: 'manage-users',
        label: 'Manage Users',
        onClick: () => setDialog('manage-users'),
      })
    }

    return items
  })()

  // Both sections are substantial — a permission matrix and a user grid — so
  // this record keeps its rail, unlike the thinner settings records.
  const sections: RecordSection[] = [
    { id: RoleSections.Permissions, label: 'Permissions' },
    { id: RoleSections.Users, label: 'Users', count: userCount },
  ]

  const renderSection = (section: string) =>
    section === RoleSections.Users ? (
      <RoleUsersGrid roleId={id} />
    ) : (
      <Permissions
        role={role!}
        permissions={role?.permissions ?? []}
        isSystemRole={isSystemRole}
        isReloading={isFetching}
      />
    )

  if (toApiResponseError(error)?.status === 404) {
    return notFound()
  }

  // Checked before the error: a Retry keeps the error until it settles, and
  // the skeleton is what shows it is under way.
  if (isLoading) {
    return <RoleDetailsLoading />
  }

  // A failed refetch counts too: Manage Permissions saves the whole list from
  // the role as loaded, so it must not open on the copy from before the
  // failure.
  if (error) {
    if (isFetching) return <RoleDetailsLoading />
    return (
      <Result
        status="error"
        title="Failed to load the role"
        subTitle="Something went wrong fetching this role."
        extra={
          <Button type="primary" onClick={() => refetch()}>
            Retry
          </Button>
        }
      />
    )
  }

  if (!role) {
    return <RoleDetailsLoading />
  }

  return (
    <>
      <RecordLayout
        sections={sections}
        defaultSection={RoleSections.Permissions}
        record={{
          name: role.name,
          parent: {
            label: 'Roles',
            href: '/settings/user-management/roles',
          },
          subtitle: 'Role Details',
          descriptor: role.description,
          tags: isSystemRole ? (
            <Tag color="warning">System Role</Tag>
          ) : undefined,
          actions:
            actionsMenuItems.length > 0 ? (
              <PageActions actionItems={actionsMenuItems} />
            ) : undefined,
        }}
      >
        {(section) => renderSection(section)}
      </RecordLayout>

      {dialog === 'edit' && (
        <EditRoleForm
          role={role}
          onFormComplete={() => setDialog(null)}
          onFormCancel={() => setDialog(null)}
        />
      )}
      {dialog === 'manage-users' && (
        <ManageRoleUsersForm
          roleId={id}
          roleName={role.name}
          onFormComplete={() => setDialog(null)}
          onFormCancel={() => setDialog(null)}
        />
      )}
      {dialog === 'delete' && (
        <DeleteRoleForm
          role={role}
          onFormComplete={() => {
            setDialog(null)
            router.push('/settings/user-management/roles')
          }}
          onFormCancel={() => setDialog(null)}
        />
      )}
    </>
  )
}

const RoleDetailsPageWithAuthorization = authorizePage(
  RoleDetailsPage,
  'Permission',
  'Permissions.Roles.View',
)

export default RoleDetailsPageWithAuthorization
