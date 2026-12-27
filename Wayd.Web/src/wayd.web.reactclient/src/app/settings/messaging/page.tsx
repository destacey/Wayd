'use client'

import PageTitle from '@/src/components/common/page-title'
import {
  WaydGrid,
  WaydGridPager,
  createActionsColumn,
  useGridPaging,
} from '@/src/components/common/wayd-grid'
import { METRIC_CARD_FLEX, MetricCard } from '@/src/components/common/metrics'
import { useMemo, useState } from 'react'
import { Button, Flex } from 'antd'
import type { ColumnDef } from '@/src/components/common/wayd-grid-core'
import type { ItemType } from 'antd/es/menu/interface'
import { authorizePage } from '@/src/components/hoc'
import useAuth from '@/src/components/contexts/auth'
import { useDocumentTitle, useLoadFailureToast } from '@/src/hooks'
import { DeadLetterMessageResponse } from '@/src/services/api/wayd.schemas'
import {
  useGetDeadLettersQuery,
  useGetMessagingCountsQuery,
} from '@/src/store/features/admin/messaging-api'
import DeadLetterDetailsDrawer from './_components/dead-letter-details-drawer'
import useDeadLetterActions, {
  shortTypeName,
} from './_components/use-dead-letter-actions'

const MessagingPage = () => {
  useDocumentTitle('Messaging')
  const [viewingDeadLetterId, setViewingDeadLetterId] = useState<string | null>(
    null,
  )
  const [drawerOpen, setDrawerOpen] = useState(false)
  const paging = useGridPaging()

  const { hasPermissionClaim } = useAuth()
  const canReplay = hasPermissionClaim('Permissions.Messaging.Run')
  const canDiscard = hasPermissionClaim('Permissions.Messaging.Delete')
  const showRowActions = canReplay || canDiscard

  const {
    data: counts,
    isLoading: countsLoading,
    error: countsError,
    refetch: refetchCounts,
  } = useGetMessagingCountsQuery()
  useLoadFailureToast(countsError, 'Failed to load the message counts.')

  // `currentData` for the rows and `data` for the pager, as in the jobs grid: a page that is still
  // loading shows no rows rather than the last page's.
  const {
    data: lastDeadLetters,
    currentData: deadLetters,
    isFetching: deadLettersFetching,
    error: deadLettersError,
    refetch: refetchDeadLetters,
  } = useGetDeadLettersQuery({
    page: paging.page,
    pageSize: paging.pageSize,
  })
  useLoadFailureToast(
    deadLettersError,
    'Failed to load the dead letter messages.',
  )

  // Replaying or discarding the last messages on the last page leaves it empty.
  paging.keepInRange(lastDeadLetters?.totalPages)

  const { handleReplay, handleDiscard } = useDeadLetterActions()

  const refresh = () => {
    refetchCounts()
    refetchDeadLetters()
  }

  const closeDetailsDrawer = () => {
    setDrawerOpen(false)
    setViewingDeadLetterId(null)
  }

  const columns = useMemo<ColumnDef<DeadLetterMessageResponse, any>[]>(() => {
    const openDetailsDrawer = (id: string) => {
      setViewingDeadLetterId(id)
      setDrawerOpen(true)
    }

    return [
      createActionsColumn<DeadLetterMessageResponse>({
        unavailable: !showRowActions,
        ariaLabel: 'Dead letter message actions',
        getItems: (deadLetter) => {
          const items: ItemType[] = []

          if (canReplay) {
            items.push({
              key: 'replay',
              label: 'Replay',
              onClick: () => handleReplay(deadLetter),
            })
          }

          if (canDiscard) {
            if (items.length > 0) {
              items.push({ key: 'divider', type: 'divider' })
            }
            items.push({
              key: 'discard',
              label: 'Discard',
              danger: true,
              onClick: () => handleDiscard(deadLetter),
            })
          }

          return items
        },
      }),
      {
        id: 'messageType',
        accessorFn: (row) => shortTypeName(row.messageType),
        header: 'Message Type',
        size: 220,
        meta: { filterType: 'set' },
        cell: ({ row }) => (
          <Button
            type="link"
            style={{ padding: 0, height: 'auto', fontSize: 'inherit' }}
            onClick={() => openDetailsDrawer(row.original.id)}
          >
            {shortTypeName(row.original.messageType)}
          </Button>
        ),
      },
      {
        id: 'exceptionType',
        accessorFn: (row) => shortTypeName(row.exceptionType),
        header: 'Exception Type',
        size: 200,
        meta: { filterType: 'set' },
      },
      {
        id: 'exceptionMessage',
        accessorFn: (row) =>
          row.hiddenArea ? 'Needs admin access' : row.exceptionMessage,
        header: 'Exception Message',
        size: 320,
      },
      {
        id: 'sentAt',
        accessorKey: 'sentAt',
        header: 'Sent At',
        meta: { columnType: 'dateTime' },
      },
      {
        id: 'attempts',
        accessorKey: 'attempts',
        header: 'Attempts',
        size: 100,
      },
      {
        id: 'replayable',
        accessorKey: 'replayable',
        header: 'Queued for Replay',
        size: 150,
        meta: { columnType: 'yesNo' },
      },
      {
        id: 'receivedAt',
        accessorKey: 'receivedAt',
        header: 'Queue',
        size: 180,
        meta: { filterType: 'set' },
      },
    ]
  }, [showRowActions, canReplay, canDiscard, handleReplay, handleDiscard])

  return (
    <div className="page-gutters">
      <PageTitle title="Messaging" />
      <Flex gap={12} wrap style={{ marginBottom: 16 }}>
        <MetricCard
          cardStyle={METRIC_CARD_FLEX}
          title="Incoming"
          value={counts?.incoming ?? 0}
          loading={countsLoading}
          tooltip="Durably persisted messages waiting to be processed. Only appears when delivery backs up — a burst of messages, database latency, or messages recovered after an unclean shutdown. Zero is the healthy state; successfully processed messages pass through too quickly to see."
        />
        <MetricCard
          cardStyle={METRIC_CARD_FLEX}
          title="Scheduled"
          value={counts?.scheduled ?? 0}
          loading={countsLoading}
          tooltip="Messages scheduled for a future time — mostly failed messages waiting out a retry cooldown (1s / 5s / 15s between attempts). Visible for the ~20 seconds a message spends retrying before it either succeeds or dead-letters."
        />
        <MetricCard
          cardStyle={METRIC_CARD_FLEX}
          title="Outbox"
          value={counts?.outgoing ?? 0}
          loading={countsLoading}
          tooltip="Outgoing messages committed with a transaction but not yet dispatched. Only appears during a dispatch backlog or after an unclean shutdown. Zero is the healthy state."
        />
        <MetricCard
          cardStyle={METRIC_CARD_FLEX}
          title="Dead Letters"
          value={counts?.deadLetter ?? 0}
          loading={countsLoading}
          valueStyle={
            counts?.deadLetter ? { color: 'var(--ant-color-error)' } : undefined
          }
          tooltip="Messages that failed every retry attempt. Unlike the other buckets, these are kept for 30 days unless you replay or discard them below — this is the tile to watch."
        />
        <MetricCard
          cardStyle={METRIC_CARD_FLEX}
          title="Handled"
          value={counts?.handled ?? 0}
          loading={countsLoading}
          tooltip="Successfully processed messages kept briefly (5 minutes) for duplicate detection, then purged. Messages executed in-memory are never persisted at all, so this is usually zero — successful work leaves no trace here. See the application logs for message history."
        />
      </Flex>
      <WaydGrid
        columns={columns}
        data={deadLetters?.items}
        onRefresh={refresh}
        isLoading={!deadLetters && deadLettersFetching}
        persistStateKey="settings-messaging-dead-letters"
        csvFileName="dead-letter-messages"
        emptyMessage="The dead letter queue is empty."
        rightSlot={
          <WaydGridPager
            paging={paging}
            totalCount={lastDeadLetters?.totalCount}
            noun="messages"
          />
        }
      />
      {viewingDeadLetterId !== null && (
        <DeadLetterDetailsDrawer
          deadLetterId={viewingDeadLetterId}
          drawerOpen={drawerOpen}
          onDrawerClose={closeDetailsDrawer}
        />
      )}
    </div>
  )
}

const PageWithAuthorization = authorizePage(
  MessagingPage,
  'Permission',
  'Permissions.Messaging.View',
)

export default PageWithAuthorization
