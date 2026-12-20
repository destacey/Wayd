'use client'

import { Card, Flex, Skeleton, Tag, Typography } from 'antd'
import { FC } from 'react'
import { LoadFailedAlert, loadFailed } from '@/src/components/common'
import {
  MetricSetMetricDto,
  MetricValueDto,
} from '@/src/services/api/wayd.schemas'
import {
  MetricSubject,
  useGetMetricSetQuery,
  useGetMetricValuesQuery,
} from '@/src/store/features/common/metrics-api'
import MetricCard, { METRIC_CARD_FLEX } from '../metric-card'
import MetricSetDrawer from './metric-set-drawer'
import { metricReading, PeriodNoun, readingDetail } from './metric-readings'

const { Text } = Typography

export interface MetricSetSectionProps {
  subject: MetricSubject
  /** What a metric's window counts on this record: sprints, or cadence periods. */
  periodNounFor?: (code: string) => PeriodNoun
  /** Where a metric's card leads, such as the report behind it; none for a card that leads nowhere. */
  onOpenMetric?: (metric: MetricSetMetricDto) => (() => void) | undefined
  /** Whether the drawer that configures the metrics is open; it opens only for whoever may change them. */
  configuring?: boolean
  /** Called when the configuring drawer closes. */
  onConfigured?: () => void
}

interface MetricSetCardProps {
  metric: MetricSetMetricDto
  value?: MetricValueDto
  loading: boolean
  periodNoun: PeriodNoun
  onClick?: () => void
}

const MetricSetCard: FC<MetricSetCardProps> = ({
  metric,
  value,
  loading,
  periodNoun,
  onClick,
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
      // skeleton would misstate as on its way.
      value={reading.value ?? '—'}
      precision={reading.value === undefined ? undefined : reading.precision}
      suffix={reading.value === undefined ? undefined : reading.suffix}
      loading={loading}
      onClick={onClick}
      cardStyle={METRIC_CARD_FLEX}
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

/**
 * A record's chosen metrics, one card each in the set's order. The record's
 * page offers to configure them among its actions, and opens the drawer here.
 * The set and its values load separately, so the cards take their place while
 * the values are computed.
 */
const MetricSetSection: FC<MetricSetSectionProps> = ({
  subject,
  periodNounFor = () => 'sprints',
  onOpenMetric,
  configuring = false,
  onConfigured,
}) => {
  const setQuery = useGetMetricSetQuery(subject, { skip: !subject.subjectId })
  const valuesQuery = useGetMetricValuesQuery(subject, {
    skip: !subject.subjectId,
  })
  const set = setQuery.data

  const header = (
    <Text strong style={{ fontSize: 14 }}>
      Metrics
    </Text>
  )

  if (!set && loadFailed(setQuery))
    return (
      <Flex vertical gap="small">
        {header}
        <LoadFailedAlert query={setQuery} title="Failed to load the metrics." />
      </Flex>
    )

  if (!set) {
    if (!setQuery.isLoading) return null
    return (
      <Flex vertical gap="small">
        {header}
        <Card size="small">
          <Skeleton active title={false} paragraph={{ rows: 2 }} />
        </Card>
      </Flex>
    )
  }

  const values = new Map((valuesQuery.data ?? []).map((v) => [v.code, v]))
  // A metric the values do not cover yet, such as one just added while the
  // values reload, is still on its way, not without a value.
  const loadingValue = (code: string) =>
    valuesQuery.isFetching && !values.has(code)

  return (
    <Flex vertical gap="small">
      {header}
      {!valuesQuery.data && loadFailed(valuesQuery) && (
        <LoadFailedAlert
          query={valuesQuery}
          title="Failed to compute the metrics."
        />
      )}
      {set.metrics.length === 0 ? (
        <Card size="small">
          <Text type="secondary">No metrics are chosen.</Text>
        </Card>
      ) : (
        <Flex wrap gap={16}>
          {set.metrics.map((metric) => (
            <MetricSetCard
              key={metric.code}
              metric={metric}
              value={values.get(metric.code)}
              loading={loadingValue(metric.code)}
              periodNoun={periodNounFor(metric.code)}
              onClick={onOpenMetric?.(metric)}
            />
          ))}
        </Flex>
      )}
      {configuring && set.canManage && (
        <MetricSetDrawer
          subject={subject}
          set={set}
          periodNounFor={periodNounFor}
          onClose={() => onConfigured?.()}
        />
      )}
    </Flex>
  )
}

export default MetricSetSection
