'use client'

import {
  IsoDayOfWeek,
  KpiMetricDto,
  KpiMetricSourceRequest,
  KpiSnapshotFrequency,
} from '@/src/services/api/wayd.schemas'
import { toCalendarDate } from '@/src/utils/calendar-date'
import { Alert, Button, DatePicker, Flex, Form, Radio, Select } from 'antd'
import dayjs, { Dayjs } from 'dayjs'

const { Item } = Form

/** The fields that say which metric a KPI is computed from, and when. */
export interface KpiMetricSourceValues {
  metricCode?: string
  frequency?: KpiSnapshotFrequency
  weekday?: IsoDayOfWeek
  backfillFrom?: Dayjs | null
}

/** A weekly snapshot is taken as of Sunday unless the person chooses. */
export const defaultMetricSourceValues: KpiMetricSourceValues = {
  frequency: KpiSnapshotFrequency.Weekly,
  weekday: IsoDayOfWeek.Sunday,
}

const weekdayOptions = [
  IsoDayOfWeek.Monday,
  IsoDayOfWeek.Tuesday,
  IsoDayOfWeek.Wednesday,
  IsoDayOfWeek.Thursday,
  IsoDayOfWeek.Friday,
  IsoDayOfWeek.Saturday,
  IsoDayOfWeek.Sunday,
].map((day) => ({ value: day, label: day }))

/** The metric source the API takes from the fields, or none without a metric. */
export const toMetricSourceRequest = (
  values: KpiMetricSourceValues,
): KpiMetricSourceRequest | undefined =>
  values.metricCode && values.frequency
    ? {
        metricCode: values.metricCode,
        frequency: values.frequency,
        weekday:
          values.frequency === KpiSnapshotFrequency.Weekly
            ? (values.weekday ?? IsoDayOfWeek.Sunday)
            : undefined,
      }
    : undefined

/** The backfill start the API takes from the fields, if one was chosen. */
export const toBackfillFrom = (values: KpiMetricSourceValues) =>
  values.backfillFrom ? toCalendarDate(values.backfillFrom) : undefined

/**
 * Whether a day cannot start a backfill: before `earliest` (a cumulative KPI's
 * anchor), or after today. The server computes only snapshot days that are
 * over in the system time zone, so the picker need not judge which those are.
 */
export const isOutsideBackfillRange = (
  day: Dayjs,
  earliest: Dayjs | undefined,
  today: Dayjs = dayjs(),
) => (!!earliest && day.isBefore(earliest, 'day')) || day.isAfter(today, 'day')

/**
 * Puts an error on the field that holds it: the API names the metric's parts
 * under `metric` (`metric.metricCode`).
 */
export const metricErrorsOnField = (key: string) => {
  if (/(^|\.)metric\.metricCode$/i.test(key)) return 'metricCode'
  if (/(^|\.)metric\.frequency$/i.test(key)) return 'frequency'
  if (/(^|\.)metric\.weekday$/i.test(key)) return 'weekday'
  return undefined
}

export interface KpiMetricSourceFieldsProps {
  metrics: KpiMetricDto[]
  isLoading?: boolean
  /** Called with the metric chosen, so the form can offer its unit, direction and window. */
  onMetricChange?: (metric: KpiMetricDto | undefined) => void
  /** Help under the metric list, such as why some metrics are missing. */
  metricExtra?: string
  /** The earliest day history can be computed from, such as a cumulative KPI's anchor. */
  earliestBackfill?: Dayjs
  /** The metrics could not be loaded; the list is empty for that reason, not because none apply. */
  loadFailed?: boolean
  /** Asks for the metrics again after a failure. */
  onRetry?: () => void
}

/**
 * Picks the metric a KPI is computed from, the day each value is taken as of,
 * and optionally the day to compute its history from. Lives inside a `Form`
 * whose values include {@link KpiMetricSourceValues}.
 */
const KpiMetricSourceFields = ({
  metrics,
  isLoading,
  onMetricChange,
  metricExtra,
  earliestBackfill,
  loadFailed,
  onRetry,
}: KpiMetricSourceFieldsProps) => {
  return (
    <>
      {loadFailed && (
        <Alert
          type="error"
          showIcon
          title="The metrics could not be loaded."
          action={
            onRetry && (
              <Button size="small" onClick={onRetry}>
                Retry
              </Button>
            )
          }
          style={{ marginBottom: 12 }}
        />
      )}
      <Item
        label="Metric"
        name="metricCode"
        rules={[{ required: true, message: 'A metric is required' }]}
        extra={metricExtra}
      >
        <Select
          loading={isLoading}
          placeholder="Choose a metric"
          options={metrics.map((m) => ({ value: m.code, label: m.name }))}
          optionRender={(option) => {
            const metric = metrics.find((m) => m.code === option.value)
            return (
              <Flex vertical>
                <span>{metric?.name}</span>
                <span
                  style={{
                    fontSize: 12,
                    color: 'var(--ant-color-text-secondary)',
                    whiteSpace: 'normal',
                  }}
                >
                  {metric?.description}
                </span>
              </Flex>
            )
          }}
          onChange={(code: string | undefined) =>
            onMetricChange?.(metrics.find((m) => m.code === code))
          }
        />
      </Item>
      <Flex gap={12} wrap align="flex-start">
        <Item
          label="Take a value"
          name="frequency"
          rules={[{ required: true }]}
          style={{ flex: '1 1 200px' }}
        >
          <Radio.Group
            options={[
              { value: KpiSnapshotFrequency.Weekly, label: 'Weekly' },
              {
                value: KpiSnapshotFrequency.Monthly,
                label: 'Monthly, as of the last day',
              },
            ]}
          />
        </Item>
        <Item
          noStyle
          shouldUpdate={(prev, next) => prev.frequency !== next.frequency}
        >
          {({ getFieldValue }) =>
            getFieldValue('frequency') === KpiSnapshotFrequency.Weekly && (
              <Item
                label="As of"
                name="weekday"
                rules={[{ required: true, message: 'A weekday is required' }]}
                style={{ flex: '1 1 160px' }}
              >
                <Select options={weekdayOptions} />
              </Item>
            )
          }
        </Item>
      </Flex>
      <Item
        label="Compute history from"
        name="backfillFrom"
        extra="Optional. One value per snapshot day from this day up to the last one that is over; leave blank to start with the next snapshot day."
      >
        <DatePicker
          style={{ width: '100%' }}
          format="MMM D, YYYY"
          disabledDate={(day) => isOutsideBackfillRange(day, earliestBackfill)}
        />
      </Item>
    </>
  )
}

export default KpiMetricSourceFields
