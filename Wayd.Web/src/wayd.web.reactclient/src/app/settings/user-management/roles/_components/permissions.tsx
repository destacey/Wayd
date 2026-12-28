'use client'

import useAuth from '@/src/components/contexts/auth'
import { useMessage } from '@/src/components/contexts/messaging'
import useTheme from '@/src/components/contexts/theme'
import { useGetPermissionsQuery } from '@/src/store/features/user-management/permissions-api'
import { useUpdatePermissionsMutation } from '@/src/store/features/user-management/roles-api'
import {
  Alert,
  Button,
  Collapse,
  Divider,
  Flex,
  Input,
  Space,
  Spin,
  Switch,
  Tag,
  Tooltip,
  Typography,
} from 'antd'
import { SearchOutlined } from '@ant-design/icons'
import { useEffect, useState } from 'react'
import { RoleDto } from '@/src/services/api/wayd.schemas'
import { apiErrorMessage } from '@/src/utils'

const { Title } = Typography

interface PermissionsProps {
  role: RoleDto
  permissions: string[]
  isSystemRole: boolean
  /**
   * Whether the role is reloading. A save sends the whole list, so neither
   * editing nor saving starts from a copy a reload is about to replace.
   */
  isReloading?: boolean
}

interface PermissionItem {
  name: string
  description: string
  isPrivileged: boolean
  /** Whether the Admin role goes without it. */
  isRoot: boolean
}

interface PermissionGroup {
  name: string
  permissions: PermissionItem[]
}

interface PermissionCategory {
  name: string
  groups: PermissionGroup[]
}

const Permissions = (props: PermissionsProps) => {
  const sourcePermissions = props.permissions ?? []
  const [permissions, setPermissions] = useState<string[]>(sourcePermissions)
  const [searchText, setSearchText] = useState('')
  const [expandedKeys, setExpandedKeys] = useState<string[]>([])
  const [isEditMode, setIsEditMode] = useState(false)
  const [isSaving, setIsSaving] = useState(false)

  const { hasPermissionClaim } = useAuth()
  const messageApi = useMessage()
  const theme = useTheme()

  const canUpdate =
    hasPermissionClaim('Permissions.Roles.Manage') && !props.isSystemRole

  const {
    data: permissionsData,
    isLoading,
    isFetching: permissionsFetching,
    error: permissionsError,
    refetch: refetchPermissions,
  } = useGetPermissionsQuery()

  const [updatePermissions] = useUpdatePermissionsMutation()

  const isDirty = (() => {
    if (!isEditMode) return false
    if (permissions.length !== sourcePermissions.length) return true
    const sorted = [...permissions].sort()
    const sortedProps = [...sourcePermissions].sort()
    return sorted.some((p, i) => p !== sortedProps[i])
  })()

  useEffect(() => {
    if (!isDirty) return

    const message =
      'You have unsaved permission changes. Are you sure you want to leave?'

    // Browser navigation (refresh, close tab, external URL)
    const handleBeforeUnload = (e: BeforeUnloadEvent) => {
      e.preventDefault()
    }

    // Client-side navigation (capture phase to intercept before Next.js).
    //
    // Two kinds of target: real links, and the record section rail, whose
    // entries are `role="tab"` buttons rather than anchors — changing section
    // swaps the whole page body, so it loses unsaved edits exactly as a link
    // would, but `closest('a')` never sees it.
    const handleClick = (e: MouseEvent) => {
      const target = e.target as HTMLElement
      const tab = target.closest('[role="tab"]')
      if (tab) {
        // Re-selecting the open section changes nothing, so it needs no guard.
        if (tab.getAttribute('aria-selected') === 'true') return
        if (!window.confirm(message)) {
          e.preventDefault()
          e.stopPropagation()
        }
        return
      }

      const anchor = target.closest('a')
      if (!anchor) return
      const href = anchor.getAttribute('href')
      if (!href || href === '#') return
      if (
        anchor.target === '_blank' ||
        anchor.hasAttribute('download') ||
        anchor.href === window.location.href
      )
        return
      if (!window.confirm(message)) {
        e.preventDefault()
        e.stopPropagation()
      }
    }

    // The rail is keyboard-operable too, and Enter/Space there changes section
    // without ever producing a click.
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key !== 'Enter' && e.key !== ' ') return
      const tab = (e.target as HTMLElement).closest('[role="tab"]')
      if (!tab || tab.getAttribute('aria-selected') === 'true') return
      if (!window.confirm(message)) {
        e.preventDefault()
        e.stopPropagation()
      }
    }

    window.addEventListener('beforeunload', handleBeforeUnload)
    document.addEventListener('click', handleClick, true)
    document.addEventListener('keydown', handleKeyDown, true)
    return () => {
      window.removeEventListener('beforeunload', handleBeforeUnload)
      document.removeEventListener('click', handleClick, true)
      document.removeEventListener('keydown', handleKeyDown, true)
    }
  }, [isDirty])

  const categories = (() => {
    if (!permissionsData) return []
    const categoryMap = new Map<string, Map<string, PermissionItem[]>>()

    permissionsData.forEach((permission) => {
      const categoryName = permission.category || 'Other'
      if (!categoryMap.has(categoryName)) {
        categoryMap.set(categoryName, new Map())
      }
      const groupMap = categoryMap.get(categoryName)!
      if (!groupMap.has(permission.resource)) {
        groupMap.set(permission.resource, [])
      }
      groupMap.get(permission.resource)!.push({
        name: permission.name,
        description: permission.description,
        isPrivileged: permission.isPrivileged,
        isRoot: permission.isRoot,
      })
    })

    const result: PermissionCategory[] = []
    categoryMap.forEach((groupMap, categoryName) => {
      const groups: PermissionGroup[] = []
      groupMap.forEach((perms, resourceName) => {
        groups.push({ name: resourceName, permissions: perms })
      })
      groups.sort((a, b) => a.name.localeCompare(b.name))
      result.push({ name: categoryName, groups })
    })

    return result.sort((a, b) => a.name.localeCompare(b.name))
  })()

  const allGroups = categories.flatMap((c) => c.groups)

  const groupTotalCountMap = (() => {
    const map = new Map<string, number>()
    allGroups.forEach((group) => {
      map.set(group.name, group.permissions.length)
    })
    return map
  })()

  const filteredCategories = (() => {
    if (!searchText) return categories
    const lower = searchText.toLowerCase()
    return categories
      .map((category) => {
        const categoryMatch = category.name.toLowerCase().includes(lower)
        if (categoryMatch) return category
        const filteredGroups = category.groups
          .map((group) => {
            const groupMatch = group.name.toLowerCase().includes(lower)
            if (groupMatch) return group
            const filteredPerms = group.permissions.filter(
              (p) =>
                p.name.toLowerCase().includes(lower) ||
                p.description.toLowerCase().includes(lower),
            )
            if (filteredPerms.length === 0) return null
            return { ...group, permissions: filteredPerms }
          })
          .filter(Boolean) as PermissionGroup[]
        if (filteredGroups.length === 0) return null
        return { ...category, groups: filteredGroups }
      })
      .filter(Boolean) as PermissionCategory[]
  })()

  const allFilteredGroups = filteredCategories.flatMap((c) => c.groups)

  const effectivePermissionsSet = new Set(isEditMode ? permissions : sourcePermissions)

  const displayCategories = (() => {
    if (isEditMode) return filteredCategories
    return filteredCategories
      .map((category) => {
        const groups = category.groups
          .map((group) => {
            const permissionsInRole = group.permissions.filter((p) =>
              effectivePermissionsSet.has(p.name),
            )
            if (permissionsInRole.length === 0) return null
            return { ...group, permissions: permissionsInRole }
          })
          .filter(Boolean) as PermissionGroup[]
        if (groups.length === 0) return null
        return { ...category, groups }
      })
      .filter(Boolean) as PermissionCategory[]
  })()

  const allDisplayGroups = displayCategories.flatMap((c) => c.groups)

  const hasPermission = (permission: string) => effectivePermissionsSet.has(permission)

  const handlePermissionChange = (item: PermissionItem) => {
    if (!hasPermission(item.name)) {
      setPermissions([...permissions, item.name])
    } else {
      setPermissions(permissions.filter((p) => p !== item.name))
    }
  }

  const handleToggleGroup = (group: PermissionGroup, checked: boolean) => {
    const permSet = new Set(permissions)
    group.permissions.forEach((p) => {
      if (checked) {
        permSet.add(p.name)
      } else {
        permSet.delete(p.name)
      }
    })
    setPermissions(Array.from(permSet))
  }

  const handleSelectAll = (select: boolean) => {
    if (select) {
      // One the Admin role goes without is for someone to choose by itself.
      const allNames = allGroups.flatMap((g) =>
        g.permissions.filter((p) => !p.isRoot).map((p) => p.name),
      )
      setPermissions([...new Set([...permissions, ...allNames])])
    } else {
      const allNames = new Set(
        allGroups.flatMap((g) => g.permissions.map((p) => p.name)),
      )
      setPermissions(permissions.filter((p) => !allNames.has(p)))
    }
  }

  const handleExpandAll = () => {
    setExpandedKeys(allDisplayGroups.map((g) => g.name))
  }

  const handleCollapseAll = () => {
    setExpandedKeys([])
  }

  const isAllExpanded =
    allDisplayGroups.length > 0 &&
    expandedKeys.length === allDisplayGroups.length

  const getGroupSelectedCount = (group: PermissionGroup) =>
    group.permissions.filter((p) => hasPermission(p.name)).length

  const handleSave = async () => {
    setIsSaving(true)
    try {
      await updatePermissions({
        roleId: props.role.id,
        permissions: permissions,
      }).unwrap()

      messageApi.success('Permissions saved successfully')
      setIsEditMode(false)
    } catch (error) {
      messageApi.error(apiErrorMessage(error, 'Failed to save permissions'))
    } finally {
      setIsSaving(false)
    }
  }

  const handleCancelEdit = () => {
    setIsEditMode(false)
    setPermissions(sourcePermissions)
  }

  if (isLoading) return <Spin size="small" />

  // Without the catalogue no permission shows, which would read as a role
  // granting nothing.
  if (permissionsError) {
    return (
      <Alert
        type="error"
        showIcon
        title="Failed to load the permissions."
        action={
          <Button
            size="small"
            loading={permissionsFetching}
            onClick={() => refetchPermissions()}
          >
            Retry
          </Button>
        }
      />
    )
  }

  const buildCollapseItems = (groups: PermissionGroup[]) =>
    groups.map((group) => {
      const selectedCount = getGroupSelectedCount(group)
      const totalCount =
        groupTotalCountMap.get(group.name) ?? group.permissions.length
      const allSelected = selectedCount === totalCount

      return {
        key: group.name,
        label: <span style={{ fontWeight: 600 }}>{group.name}</span>,
        extra: (
          <Flex align="center" gap={8} onClick={(e) => e.stopPropagation()}>
            <Tag
              color={
                selectedCount === totalCount
                  ? 'success'
                  : selectedCount > 0
                    ? 'warning'
                    : undefined
              }
            >
              {selectedCount} of {totalCount}
            </Tag>
            {isEditMode && canUpdate ? (
              <>
                <span
                  style={{
                    fontSize: 13,
                    color: theme.token.colorTextSecondary,
                  }}
                >
                  Toggle All
                </span>
                <Switch
                  size="small"
                  checked={allSelected}
                  onChange={(checked) => handleToggleGroup(group, checked)}
                />
              </>
            ) : null}
          </Flex>
        ),
        children: (
          <div>
            {group.permissions.map((permission, idx) => (
              <div key={permission.name}>
                {idx > 0 && <Divider style={{ margin: '8px 0' }} />}
                <Flex
                  justify="space-between"
                  align="center"
                  style={{ padding: '4px 0' }}
                >
                  <div>
                    <div style={{ fontWeight: 600 }}>
                      {permission.description}
                      {permission.isPrivileged && (
                        <Tooltip title="Changes other people's access. Holders are out of reach of user administrators without Manage Privileged Users.">
                          <Tag
                            color="warning"
                            tabIndex={0}
                            style={{ marginInlineStart: 'var(--ant-margin-xs)' }}
                          >
                            Privileged
                          </Tag>
                        </Tooltip>
                      )}
                      {permission.isRoot && (
                        <Tooltip title="The Admin role does not include it, and Select All leaves it out. Switch it on only for the people who need it.">
                          <Tag
                            tabIndex={0}
                            style={{
                              marginInlineStart: 'var(--ant-margin-xs)',
                            }}
                          >
                            Not in Admin
                          </Tag>
                        </Tooltip>
                      )}
                    </div>
                    <div
                      style={{
                        fontSize: 13,
                        color: theme.token.colorTextSecondary,
                      }}
                    >
                      {permission.name}
                    </div>
                  </div>
                  {isEditMode && canUpdate ? (
                    <Switch
                      checked={hasPermission(permission.name)}
                      onChange={() => handlePermissionChange(permission)}
                    />
                  ) : null}
                </Flex>
              </div>
            ))}
          </div>
        ),
      }
    })

  return (
    <div>
      <Flex
        align="center"
        justify="space-between"
        style={{ marginBottom: 16, gap: 12, flexWrap: 'wrap' }}
      >
        <Input
          placeholder="Search permissions..."
          prefix={<SearchOutlined />}
          value={searchText}
          onChange={(e) => setSearchText(e.target.value)}
          allowClear
          style={{ maxWidth: 300, flex: '1 1 220px' }}
        />
        <Space>
          {isEditMode && canUpdate ? (
            <>
              <a onClick={() => handleSelectAll(true)}>Select All</a>
              <a onClick={() => handleSelectAll(false)}>Unselect All</a>
              <a onClick={isAllExpanded ? handleCollapseAll : handleExpandAll}>
                {isAllExpanded ? 'Collapse All' : 'Expand All'}
              </a>
              <Button onClick={handleCancelEdit}>Cancel</Button>
              <Button
                type="primary"
                loading={isSaving}
                onClick={handleSave}
                disabled={!isDirty || props.isReloading}
              >
                Save Permissions
              </Button>
            </>
          ) : (
            <>
              <a onClick={isAllExpanded ? handleCollapseAll : handleExpandAll}>
                {isAllExpanded ? 'Collapse All' : 'Expand All'}
              </a>
              {canUpdate && (
                <Button
                  type="default"
                  disabled={props.isReloading}
                  onClick={() => {
                    setPermissions(sourcePermissions)
                    setIsEditMode(true)
                  }}
                >
                  Manage Permissions
                </Button>
              )}
            </>
          )}
        </Space>
      </Flex>

      {displayCategories.map((category) => (
        <div key={category.name} style={{ marginBottom: 16 }}>
          <Title level={5} style={{ marginBottom: 8 }}>
            {category.name}
          </Title>
          <Collapse
            activeKey={expandedKeys}
            onChange={(keys) => setExpandedKeys(keys as string[])}
            items={buildCollapseItems(category.groups)}
          />
        </div>
      ))}
    </div>
  )
}

export default Permissions
