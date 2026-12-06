'use client'

import { useState, FC, useMemo } from 'react'
import { Button, Tag, Alert, Typography, Space, Flex } from 'antd'
import { PlusOutlined } from '@ant-design/icons'
import { useGetMyPersonalAccessTokensQuery } from '@/src/store/features/user-management/personal-access-tokens-api'
import {
  PersonalAccessTokenDto,
  TokenScope,
} from '@/src/services/api/wayd.schemas'
import {
  WaydGrid,
  createActionsColumn,
  formatDateTime,
} from '@/src/components/common/wayd-grid'
import type { ColumnDef } from '@/src/components/common/wayd-grid-core'
import {
  CreatePersonalAccessTokenForm,
  DeletePersonalAccessTokenForm,
  EditPersonalAccessTokenForm,
  PersonalAccessTokenCreatedModal,
  RevokePersonalAccessTokenForm,
} from './_components'
import { apiErrorMessage } from '@/src/utils'
import type { ItemType } from 'antd/es/menu/interface'

const { Text } = Typography

const tokenStatus = (token: PersonalAccessTokenDto): string => {
  if (token.isRevoked) return 'Revoked'
  if (token.isExpired) return 'Expired'
  if (token.isActive) return 'Active'
  return 'Unknown'
}

const statusTagColor: Record<string, string | undefined> = {
  Revoked: 'error',
  Expired: 'warning',
  Active: 'success',
}

/** Renders a dateTime cell in the grid's standard format, or "Never" when unset. */
const renderDateTimeOrNever = (value: unknown) =>
  value ? formatDateTime(value) : 'Never'

const PersonalAccessTokens: FC = () => {
  const [isCreateFormVisible, setIsCreateFormVisible] = useState(false)
  const [isEditFormVisible, setIsEditFormVisible] = useState(false)
  const [editingToken, setEditingToken] =
    useState<PersonalAccessTokenDto | null>(null)
  const [newToken, setNewToken] = useState<string | null>(null)
  const [revokingToken, setRevokingToken] =
    useState<PersonalAccessTokenDto | null>(null)
  const [deletingToken, setDeletingToken] =
    useState<PersonalAccessTokenDto | null>(null)

  const {
    data: tokens,
    isLoading,
    isFetching,
    error,
    refetch,
  } = useGetMyPersonalAccessTokensQuery()

  const handleFormCreate = (token: string) => {
    setNewToken(token)
  }

  const handleFormCancel = () => {
    setIsCreateFormVisible(false)
  }

  const handleEditFormUpdate = () => {
    setIsEditFormVisible(false)
    setEditingToken(null)
  }

  const handleEditFormCancel = () => {
    setIsEditFormVisible(false)
    setEditingToken(null)
  }

  const handleTokenModalClose = () => {
    setNewToken(null)
    setIsCreateFormVisible(false)
  }

  const refresh = async () => {
    refetch()
  }

  const columns = useMemo<ColumnDef<PersonalAccessTokenDto, any>[]>(() => {
    const handleEdit = (token: PersonalAccessTokenDto) => {
      setEditingToken(token)
      setIsEditFormVisible(true)
    }

    return [
      createActionsColumn<PersonalAccessTokenDto>({
        ariaLabel: 'Token actions',
        getItems: (token) => {
          if (!token.id) return []

          const items: ItemType[] = []

          if (token.isActive) {
            items.push({
              key: 'editToken',
              label: 'Edit',
              onClick: () => handleEdit(token),
            })
            items.push({
              key: 'revokeToken',
              label: 'Revoke',
              onClick: () => setRevokingToken(token),
            })
          }

          items.push({
            key: 'deleteToken',
            label: 'Delete',
            onClick: () => setDeletingToken(token),
          })

          return items
        },
      }),
      {
        id: 'name',
        accessorKey: 'name',
        header: 'Name',
        size: 300,
      },
      {
        id: 'status',
        accessorFn: (row) => tokenStatus(row),
        header: 'Status',
        size: 120,
        meta: { filterType: 'set' },
        cell: ({ getValue }) => {
          const status = getValue() as string
          return <Tag color={statusTagColor[status]}>{status}</Tag>
        },
      },
      {
        id: 'scope',
        accessorFn: (row) =>
          row.scope === TokenScope.Read ? 'Read-only' : 'Full access',
        header: 'Access',
        size: 130,
        meta: { filterType: 'set' },
      },
      {
        id: 'expiresAt',
        accessorKey: 'expiresAt',
        header: 'Expires',
        size: 180,
        meta: { columnType: 'dateTime' },
        cell: ({ getValue }) => renderDateTimeOrNever(getValue()),
      },
      {
        id: 'lastUsedAt',
        accessorKey: 'lastUsedAt',
        header: 'Last Used',
        size: 180,
        meta: {
          columnType: 'dateTime',
          headerTooltip:
            'The last time this token was used for authentication. Updates at most once per hour.',
        },
        cell: ({ getValue }) => renderDateTimeOrNever(getValue()),
      },
    ]
  }, [])

  return (
    <Flex vertical gap="middle">
      <Space vertical size={16}>
        <Alert
          title="Personal Access Tokens (PATs)"
          description="Personal access tokens function like passwords for API authentication. Keep them secure and never share them. Each user can have up to 10 active tokens."
          type="info"
          showIcon
        />

        <Text type="secondary">
          Use this token in the <code>x-api-key</code> header when making API
          requests.
        </Text>
        <Button
          type="primary"
          icon={<PlusOutlined />}
          onClick={() => setIsCreateFormVisible(true)}
        >
          Create New Token
        </Button>
      </Space>

      {/* An empty grid would read as having no tokens. The error replaces only
          the grid: the dialogs below, the one-time secret among them, stay put
          when the refetch after a create fails. */}
      {error ? (
        <Alert
          title="Error"
          description={apiErrorMessage(
            error,
            'Failed to load personal access tokens',
          )}
          type="error"
          showIcon
          action={
            <Button size="small" loading={isFetching} onClick={() => refetch()}>
              Retry
            </Button>
          }
        />
      ) : (
        <WaydGrid
          columns={columns}
          data={tokens}
          isLoading={isLoading}
          onRefresh={refresh}
          persistStateKey="account-pats"
          csvFileName="personal-access-tokens"
          emptyMessage="No PATs found."
        />
      )}

      {isCreateFormVisible && (
        <CreatePersonalAccessTokenForm
          onFormCreate={handleFormCreate}
          onFormCancel={handleFormCancel}
        />
      )}

      {isEditFormVisible && editingToken && (
        <EditPersonalAccessTokenForm
          token={editingToken}
          onFormUpdate={handleEditFormUpdate}
          onFormCancel={handleEditFormCancel}
        />
      )}

      {revokingToken && (
        <RevokePersonalAccessTokenForm
          token={revokingToken}
          onFormComplete={() => setRevokingToken(null)}
          onFormCancel={() => setRevokingToken(null)}
        />
      )}

      {deletingToken && (
        <DeletePersonalAccessTokenForm
          token={deletingToken}
          onFormComplete={() => setDeletingToken(null)}
          onFormCancel={() => setDeletingToken(null)}
        />
      )}

      {newToken && (
        <PersonalAccessTokenCreatedModal
          token={newToken}
          onClose={handleTokenModalClose}
        />
      )}
    </Flex>
  )
}

export default PersonalAccessTokens
