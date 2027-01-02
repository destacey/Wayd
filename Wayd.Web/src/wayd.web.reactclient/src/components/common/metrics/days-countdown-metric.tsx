'use client'

import { FC } from 'react'
import { useToday } from '@/src/hooks'
import { CalendarDate, daysRemaining, percentageElapsed } from '@/src/utils'
import { IterationState } from '../../types'
import { MetricCard } from '.'

export interface DaysCountdownMetricProps {
  /**
   * The iteration's state. Only Future and Active render a card.
   */
  state: IterationState

  /**
   * Counted down to while Future; the start of the elapsed share while Active.
   */
  startDate: CalendarDate

  /**
   * Counted down to while Active.
   */
  endDate: CalendarDate

  /**
   * Optional custom labels for different states
   */
  labels?: {
    future?: string
    active?: string
  }

  /**
   * Style for the card, passed to MetricCard's `cardStyle` as the other
   * metrics do, such as `METRIC_CARD_FLEX`.
   */
  cardStyle?: React.CSSProperties
}

const DaysCountdownMetric: FC<DaysCountdownMetricProps> = ({
  state,
  startDate,
  endDate,
  labels = {},
  cardStyle,
}) => {
  const today = useToday()

  const metric = (() => {
    switch (state) {
      case IterationState.Future: {
        const daysUntilStart = daysRemaining(startDate, today)
        return {
          title: labels.future ?? 'Days Until Start',
          value: daysUntilStart,
          secondaryValue: null,
        }
      }
      case IterationState.Active: {
        const daysLeft = daysRemaining(endDate, today)
        const percentage = percentageElapsed(startDate, endDate, today)
        return {
          title: labels.active ?? 'Days Remaining',
          value: daysLeft,
          secondaryValue: `${percentage.toFixed(0)}%`,
        }
      }
      default:
        return null
    }
  })()

  if (!metric) return null

  const suffix = metric.value === 1 ? 'day' : 'days'

  return (
    <MetricCard
      title={metric.title}
      value={metric.value}
      suffix={suffix}
      secondaryValue={metric.secondaryValue ?? undefined}
      cardStyle={cardStyle}
      tooltip={
        state === IterationState.Active
          ? 'Days remaining until the iteration ends. Percentage shows how much time has elapsed.'
          : 'Days until the iteration starts.'
      }
    />
  )
}

export default DaysCountdownMetric
