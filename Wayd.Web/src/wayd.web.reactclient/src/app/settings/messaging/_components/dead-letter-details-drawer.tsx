'use client'

import { useGetDeadLetterByIdQuery } from '@/src/store/features/admin/messaging-api'
import useAuth from '@/src/components/contexts/auth'
import useElevation from '@/src/components/contexts/elevation'
import { LoadFailedAlert, loadFailed } from '@/src/components/common'
import { getDrawerWidthPixels, toApiResponseError } from '@/src/utils'
import { Alert, Button, Drawer, Flex, Result, Space } from 'antd'
import { FC, useState } from 'react'
import { LabeledContent } from '@/src/components/common/content'
import useDeadLetterActions, { shortTypeName } from './use-dead-letter-actions'

export interface DeadLetterDetailsDrawerProps {
  deadLetterId: string
  drawerOpen: boolean
  onDrawerClose: () => void
}

/** Pretty-prints the envelope body when it is valid JSON; falls back to the raw text. */
const formatBody = (body?: string | null): string | undefined => {
  if (!body) return undefined
  try {
    return JSON.stringify(JSON.parse(body), null, 2)
  } catch {
    return body
  }
}

const DeadLetterDetailsDrawer: FC<DeadLetterDetailsDrawerProps> = ({
  deadLetterId,
  drawerOpen,
  onDrawerClose,
}) => {
  const [size, setSize] = useState(() => getDrawerWidthPixels())
  const { hasPermissionClaim } = useAuth()
  const { isKnown, availableAreas, active, openElevationFor } = useElevation()

  const canReplay = hasPermissionClaim('Permissions.Messaging.Run')
  const canDiscard = hasPermissionClaim('Permissions.Messaging.Delete')

  const deadLetterQuery = useGetDeadLetterByIdQuery(deadLetterId)
  const { data: deadLetter, isLoading } = deadLetterQuery
  const failed = !deadLetter && loadFailed(deadLetterQuery)

  const { handleReplay, handleDiscard } = useDeadLetterActions()

  const body = formatBody(deadLetter?.body)

  const hiddenArea = deadLetter?.hiddenArea
  // Undefined when the user's roles do not let them elevate the area.
  const area = availableAreas.find(({ code }) => code === hiddenArea)
  // The message loaded before access came on, and has yet to load again.
  const isOutOfDate = !!hiddenArea && !!active?.areas.includes(hiddenArea)

  const hiddenReason = () => {
    if (isOutOfDate)
      return 'Admin access to its area is on. Reload the message to see them.'
    if (area)
      return `They can name a private record. Turn on admin access for ${area.name} to see them.`
    if (isKnown)
      return 'They can name a private record, and your roles do not include admin access to its area.'
    return 'They can name a private record.'
  }

  const hiddenAction = () => {
    if (isOutOfDate)
      return (
        <Button
          size="small"
          loading={deadLetterQuery.isFetching}
          onClick={() => deadLetterQuery.refetch()}
        >
          Reload
        </Button>
      )
    if (area)
      return (
        <Button size="small" onClick={() => openElevationFor(area.code)}>
          {active ? 'Add Area' : 'Turn On Admin Access'}
        </Button>
      )
  }

  const extraActions =
    deadLetter && (canReplay || canDiscard) ? (
      <Space>
        {canReplay && (
          <Button onClick={() => handleReplay(deadLetter, onDrawerClose)}>
            Replay
          </Button>
        )}
        {canDiscard && (
          <Button
            danger
            onClick={() => handleDiscard(deadLetter, onDrawerClose)}
          >
            Discard
          </Button>
        )}
      </Space>
    ) : undefined

  return (
    <Drawer
      title={
        deadLetter
          ? shortTypeName(deadLetter.messageType)
          : 'Dead Letter Message'
      }
      placement="right"
      onClose={onDrawerClose}
      open={drawerOpen}
      loading={isLoading && !failed}
      size={size}
      resizable={{
        onResize: (newSize) => setSize(newSize),
      }}
      destroyOnHidden={true}
      extra={extraActions}
    >
      {failed ? (
        toApiResponseError(deadLetterQuery.error)?.status === 404 ? (
          <Result
            status="404"
            title="Message not found"
            subTitle="It may have been replayed or discarded."
          />
        ) : (
          <LoadFailedAlert
            query={deadLetterQuery}
            title="Failed to load the dead letter message."
          />
        )
      ) : (
        <Flex vertical gap={10}>
          {hiddenArea && (
            <Alert
              type="info"
              showIcon
              title="The exception message and body are hidden"
              description={hiddenReason()}
              action={hiddenAction()}
            />
          )}
          <LabeledContent label="Message Type">
            {deadLetter?.messageType}
          </LabeledContent>
          <LabeledContent label="Exception Type">
            {deadLetter?.exceptionType}
          </LabeledContent>
          {!hiddenArea && (
            <LabeledContent label="Exception Message">
              {deadLetter?.exceptionMessage}
            </LabeledContent>
          )}
          <LabeledContent label="Sent At">
            {deadLetter?.sentAt
              ? new Date(deadLetter.sentAt).toLocaleString()
              : undefined}
          </LabeledContent>
          <LabeledContent label="Attempts">
            {deadLetter?.attempts}
          </LabeledContent>
          <LabeledContent label="Queued for Replay">
            {deadLetter?.replayable ? 'Yes' : 'No'}
          </LabeledContent>
          {deadLetter?.source && (
            <LabeledContent label="Source">{deadLetter.source}</LabeledContent>
          )}
          {deadLetter?.receivedAt && (
            <LabeledContent label="Received At (Queue)">
              {deadLetter.receivedAt}
            </LabeledContent>
          )}
          {deadLetter?.destination && (
            <LabeledContent label="Destination">
              {deadLetter.destination}
            </LabeledContent>
          )}
          {deadLetter?.correlationId && (
            <LabeledContent label="Correlation Id">
              {deadLetter.correlationId}
            </LabeledContent>
          )}
          {body && (
            <LabeledContent label="Message Body">
              <pre
                style={{
                  margin: 0,
                  padding: '8px 12px',
                  borderRadius: 'var(--ant-border-radius)',
                  backgroundColor: 'var(--ant-color-fill-quaternary)',
                  overflowX: 'auto',
                  fontSize: 'var(--ant-font-size-sm)',
                }}
              >
                {body}
              </pre>
            </LabeledContent>
          )}
        </Flex>
      )}
    </Drawer>
  )
}

export default DeadLetterDetailsDrawer
