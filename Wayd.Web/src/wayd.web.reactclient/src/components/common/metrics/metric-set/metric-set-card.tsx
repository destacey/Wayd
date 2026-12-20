'use client'

import { Tag, Typography } from 'antd'
import { CSSProperties, FC } from 'react'
import {
  MetricSetMetricDto,
  MetricValueDto,
} from '@/src/services/api/wayd.schemas'
import MetricCard, { METRIC_CARD_FLEX } from '../metric-card'
import { metricReading, PeriodNoun, readingDetail } from './metric-readings'

const { Text } = Typography

export interface MetricSetCardProps {
  metric: MetricSetMetricDto
  value?: MetricValueDto
  loading?: boolean
  periodNoun: PeriodNoun
  onClick?: () => void
  /** The card's sizing; by default a share of a wrapping flex row, as a record's page lays its cards. */
  cardStyle?: CSSProperties
}

/**
 * One metric of a record's set as a card: its value in its unit, with the
 * window and sampling it is read with, or why it has no value. The record's
 * page and the home page draw a set's metrics with it, so the two read alike.
 */
const MetricSetCard: FC<MetricSetCardProps> = ({
  metric,
  value,
  loading = false,
  periodNoun,
  onClick,
  cardStyle = METRIC_CARD_FLEX,
}) => {
  const reading = metricReading(metric, value)
  const detail = metric.applies ? readingDetail(metric, periodNoun) : undefined
  // A card that opens a report names it with what it shows, which the
  // visible title alone does not.
  const shown =
    reading.value === undefined
      ? 'no value'
      : [reading.value.toFixed(reading.precision), reading.suffix]
          .filter(Boolean)
          .join(reading.suffix === '%' ? '' : ' ')
  const ariaLabel = onClick
    ? `${metric.name}: ${shown}${detail ? `, ${detail.toLowerCase()}` : ''}. Open its report.`
    : undefined

  return (
    <MetricCard
      title={metric.name}
      ariaLabel={ariaLabel}
      tooltip={metric.description}
      // A dash for no value: the number is known not to exist, which a
      // skeleton would misstate as on its way. A value is rounded here because
      // Statistic cuts extra decimals off rather than rounding them, so 97.6%
      // would read 97% beside a report that says 98%.
      value={
        reading.value === undefined
          ? '—'
          : Number(reading.value.toFixed(reading.precision))
      }
      precision={reading.value === undefined ? undefined : reading.precision}
      suffix={reading.value === undefined ? undefined : reading.suffix}
      loading={loading}
      onClick={onClick}
      cardStyle={cardStyle}
      secondaryValue={
        !metric.applies ? (
          <Tag>No longer applies</Tag>
        ) : reading.noValueReason ? (
          <Text type="secondary" style={{ fontSize: 12 }}>
            {reading.noValueReason}
          </Text>
        ) : (
          <Text type="secondary" style={{ fontSize: 12 }}>
            {detail}
          </Text>
        )
      }
    />
  )
}

export default MetricSetCard
