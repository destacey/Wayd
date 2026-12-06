'use client'

import { FC, useState } from 'react'
import { Alert, Button, Flex, Space, Tag, Typography } from 'antd'
import { UserSessionResponse } from '@/src/services/api/wayd.schemas'
import { useGetMySessionsQuery } from '@/src/store/features/user-management/user-sessions-api'
import {
  WaydGrid,
  createActionsColumn,
  formatDateTime,
} from '@/src/components/common/wayd-grid'
import type { ColumnDef } from '@/src/components/common/wayd-grid-core'
import type { ItemType } from 'antd/es/menu/interface'
import { apiErrorMessage } from '@/src/utils'
import {
  clientHost,
  RevokeAllSessionsForm,
  RevokeSessionForm,
} from './_components'

const { Text } = Typography

const Sessions: FC = () => {
  const [revokingSession, setRevokingSession] =
    useState<UserSessionResponse | null>(null)
  const [revokingAll, setRevokingAll] = useState(false)

  const {
    data: sessions,
    isLoading,
    isFetching,
    error,
    refetch,
  } = useGetMySessionsQuery()

  const columns: ColumnDef<UserSessionResponse>[] = [
    createActionsColumn<UserSessionResponse>({
      ariaLabel: 'Session actions',
      getItems: (session): ItemType[] => [
        {
          key: 'revoke',
          label: session.clientId
            ? 'Disconnect'
            : session.isCurrent
              ? 'Sign out'
              : 'Sign out this session',
          danger: true,
          onClick: () => setRevokingSession(session),
        },
      ],
    }),
    {
      id: 'deviceLabel',
      accessorKey: 'deviceLabel',
      header: 'Device or application',
      size: 320,
      cell: ({ row }) => {
        const session = row.original
        if (session.clientId) {
          // The label is the name the application gave itself; the host of its
          // client id is the part that identifies it.
          return (
            <Flex vertical>
              <Space>
                <Text>{session.deviceLabel ?? 'Unknown application'}</Text>
                <Tag>Connected application</Tag>
              </Space>
              <Text type="secondary">{clientHost(session.clientId)}</Text>
            </Flex>
          )
        }
        return (
          <Space>
            <Text>{session.deviceLabel ?? 'Unknown device'}</Text>
            {session.isCurrent && <Tag color="success">This device</Tag>}
          </Space>
        )
      },
    },
    {
      id: 'ipAddress',
      accessorKey: 'ipAddress',
      header: 'IP address',
      size: 160,
      cell: ({ getValue }) => (getValue() as string) ?? '—',
    },
    {
      id: 'lastUsedAt',
      accessorKey: 'lastUsedAt',
      header: 'Last active',
      size: 180,
      meta: { columnType: 'dateTime' },
      cell: ({ getValue }) => formatDateTime(getValue()),
    },
    {
      id: 'createdAt',
      accessorKey: 'createdAt',
      header: 'Signed in',
      size: 180,
      meta: { columnType: 'dateTime' },
      cell: ({ getValue }) => formatDateTime(getValue()),
    },
  ]

  // An empty grid would read as having no sessions, so a failed load says so and offers a retry.
  if (error) {
    return (
      <Alert
        type="error"
        title="Unable to load sessions"
        description={apiErrorMessage(error, 'Please try again.')}
        action={
          <Button size="small" loading={isFetching} onClick={() => refetch()}>
            Retry
          </Button>
        }
      />
    )
  }

  return (
    <Flex vertical gap="middle">
      <Alert
        type="info"
        showIcon
        title="Personal access tokens are managed separately"
        description="Signing out of a device does not revoke personal access tokens. Review those on the PATs tab."
      />

      <Flex justify="space-between" align="center">
        <Text type="secondary">
          Devices currently signed in to your account. Sign out any you do not
          recognise — a signed-out device can take up to an hour to lose access.
        </Text>
        <Button
          danger
          onClick={() => setRevokingAll(true)}
          disabled={!sessions?.length}
        >
          Sign out of all devices
        </Button>
      </Flex>

      <WaydGrid
        columns={columns}
        data={sessions ?? []}
        isLoading={isLoading}
        onRefresh={refetch}
        persistStateKey="account-sessions"
        csvFileName="sessions"
        emptyMessage="No active sessions found."
      />

      {revokingSession && (
        <RevokeSessionForm
          session={revokingSession}
          onFormComplete={() => setRevokingSession(null)}
          onFormCancel={() => setRevokingSession(null)}
        />
      )}
      {revokingAll && (
        <RevokeAllSessionsForm
          onFormComplete={() => setRevokingAll(false)}
          onFormCancel={() => setRevokingAll(false)}
        />
      )}
    </Flex>
  )
}

export default Sessions
