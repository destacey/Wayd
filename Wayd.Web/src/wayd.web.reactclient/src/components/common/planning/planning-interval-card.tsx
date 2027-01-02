'use client'

import { PlanningIntervalListDto } from '@/src/services/api/wayd.schemas'
import { useToday } from '@/src/hooks'
import { daysRemaining, formatCalendarDate } from '@/src/utils'
import { Card, Space, Typography } from 'antd'
import Link from 'next/link'
import { IterationState } from '../../types'
import { useGetPlanningIntervalIterationsQuery } from '@/src/store/features/planning/planning-interval-api'

const { Text } = Typography

export interface PlanningIntervalCardProps {
  planningInterval: PlanningIntervalListDto
}

const DaysCountdownLabel = ({
  planningInterval,
}: {
  planningInterval: PlanningIntervalListDto
}) => {
  const today = useToday()

  switch (planningInterval.state.id as IterationState) {
    case IterationState.Future:
      return (
        <Text>
          ({daysRemaining(planningInterval.start, today)} days until start)
        </Text>
      )
    case IterationState.Active:
      return (
        <Text>
          ({daysRemaining(planningInterval.end, today)} days remaining)
        </Text>
      )
    default:
      return null
  }
}

const PlanningIntervalCard = ({
  planningInterval,
}: PlanningIntervalCardProps) => {
  const { data: iterationsData } = useGetPlanningIntervalIterationsQuery(
    planningInterval.key,
    {
      skip: planningInterval?.state.name !== 'Active',
    },
  )

  const activeIteration = iterationsData?.find(
    (iteration) => iteration.state === 'Active',
  )

  if (!planningInterval) return null

  return (
    <Card size="small" title={planningInterval.name}>
      <Space vertical>
        <Space wrap>
          {formatCalendarDate(planningInterval.start)}
          <Text type="secondary"> - </Text>
          {formatCalendarDate(planningInterval.end)}
          <DaysCountdownLabel planningInterval={planningInterval} />
        </Space>
        <Space>
          <Link href={`/planning/planning-intervals/${planningInterval.key}`}>
            Overview
          </Link>
          <Text type="secondary"> | </Text>
          <Link
            href={`/planning/planning-intervals/${planningInterval.key}?section=plan-review`}
          >
            Plan Review
          </Link>
          {activeIteration && (
            <>
              <Text type="secondary"> | </Text>
              <Link
                href={`/planning/planning-intervals/${planningInterval.key}/iterations/${activeIteration.key}`}
              >
                {activeIteration.name}
              </Link>
            </>
          )}
        </Space>
      </Space>
    </Card>
  )
}

export default PlanningIntervalCard
