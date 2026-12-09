'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { IntakeRequestDetailsDto } from '@/src/services/api/wayd.schemas'
import {
  useChangeIntakeRequestStatusMutation,
  useGetIntakeRequestStatusOptionsQuery,
} from '@/src/store/features/demand-management/demand-management-api'
import { formErrorFeedback } from '@/src/utils'
import { DownOutlined } from '@ant-design/icons'
import { Button, Dropdown } from 'antd'
import { FC, useState } from 'react'
import {
  asksTheRequester,
  finishesBeforeDeliverablesMet,
} from './change-intake-request-status-form'

export interface MoveIntakeRequestButtonProps {
  request: IntakeRequestDetailsDto
  /**
   * Opens the status form on a move that needs more than a click: a reason, the surviving request, for Waiting
   * on Requester the question to ask, or a warning that the request would finish before its deliverables are met.
   */
  onNeedsDetail: (statusId: string) => void
}

/**
 * The request's workflow at hand: every status it can move to, in the workflow's order. A move that needs
 * nothing happens on the click; one that needs a reason the requester reads, the request a duplicate gives way
 * to, or, for Waiting on Requester, the question being asked, opens the status form on that status. The
 * statuses are fetched when the menu first opens.
 */
const MoveIntakeRequestButton: FC<MoveIntakeRequestButtonProps> = ({
  request,
  onNeedsDetail,
}) => {
  const messageApi = useMessage()
  const [opened, setOpened] = useState(false)
  const { data: options, isFetching } = useGetIntakeRequestStatusOptionsQuery(
    request.summary.id,
    { skip: !opened },
  )
  const [changeStatus, { isLoading: isMoving }] =
    useChangeIntakeRequestStatusMutation()

  const move = async (statusId: string) => {
    const option = options?.find((o) => o.id === statusId)
    if (!option) return
    if (
      option.needsReason ||
      option.needsSurvivingRequest ||
      asksTheRequester(option) ||
      finishesBeforeDeliverablesMet(request, option)
    ) {
      onNeedsDetail(statusId)
      return
    }
    try {
      await changeStatus({ requestId: request.summary.id, statusId }).unwrap()
      messageApi.success(`Moved to ${option.name}.`)
    } catch (error) {
      // A click has no field to mark, so a 422 shows its own messages.
      messageApi.error(
        formErrorFeedback(error, 'Failed to change the status.', {
          fieldNames: [],
        }).message,
      )
    }
  }

  return (
    <Dropdown
      trigger={['click']}
      onOpenChange={(open) => open && setOpened(true)}
      menu={{
        items: isFetching
          ? [{ key: 'loading', label: 'Loading…', disabled: true }]
          : (options ?? []).map((o) => ({
              key: o.id,
              label: o.name,
            })),
        onClick: ({ key }) => move(key),
      }}
    >
      <Button loading={isMoving}>
        Move to <DownOutlined />
      </Button>
    </Dropdown>
  )
}

export default MoveIntakeRequestButton
