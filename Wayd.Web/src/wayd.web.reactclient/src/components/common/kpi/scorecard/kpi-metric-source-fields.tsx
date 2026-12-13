'use client'

import {
  IsoDayOfWeek,
  KpiMetricDto,
  KpiMetricSourceDto,
  KpiMetricSourceRequest,
  KpiOutlierMethod,
  KpiSampleStatistic,
  KpiSamplingDto,
  KpiSnapshotFrequency,
} from '@/src/services/api/wayd.schemas'
import { toCalendarDate } from '@/src/utils/calendar-date'
import {
  Alert,
  Button,
  DatePicker,
  Flex,
  Form,
  InputNumber,
  Radio,
  Select,
} from 'antd'
import dayjs, { Dayjs } from 'dayjs'

const { Item } = Form

/**
 * The fields that say which metric a KPI is computed from, and when; and, for
 * a metric measured over a sample of items, how it reduces them to one value.
 */
export interface KpiMetricSourceValues {
  metricCode?: string
  frequency?: KpiSnapshotFrequency
  weekday?: IsoDayOfWeek
  backfillFrom?: Dayjs | null
  sampleStatistic?: KpiSampleStatistic
  samplePercentile?: number
  sampleOutlierMethod?: KpiOutlierMethod
}

/** The sampling fields for a sampling, all blank for none. */
export const samplingValues = (
  sampling: KpiSamplingDto | null | undefined,
): Pick<
  KpiMetricSourceValues,
  'sampleStatistic' | 'samplePercentile' | 'sampleOutlierMethod'
> => ({
  sampleStatistic: sampling?.statistic,
  samplePercentile: sampling?.percentile,
  sampleOutlierMethod: sampling?.outlierMethod,
})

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
        sampling: values.sampleStatistic
          ? {
              statistic: values.sampleStatistic,
              percentile: values.samplePercentile ?? 100,
              outlierMethod:
                values.sampleOutlierMethod ?? KpiOutlierMethod.Balanced,
            }
          : undefined,
      }
    : undefined

/** Whether the sampling fields differ from `sampling`. */
export const samplingDiffers = (
  values: Partial<KpiMetricSourceValues>,
  sampling: KpiSamplingDto | null | undefined,
) =>
  values.sampleStatistic !== sampling?.statistic ||
  values.samplePercentile !== sampling?.percentile ||
  values.sampleOutlierMethod !== sampling?.outlierMethod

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
  if (/(^|\.)metric\.sampling\.statistic$/i.test(key)) return 'sampleStatistic'
  if (/(^|\.)metric\.sampling\.percentile$/i.test(key))
    return 'samplePercentile'
  if (/(^|\.)metric\.sampling\.outlierMethod$/i.test(key))
    return 'sampleOutlierMethod'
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
  /**
   * The source the KPI has now, when changing one: choosing its metric again
   * restores its sampling rather than the metric's default.
   */
  current?: KpiMetricSourceDto | null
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
  current,
}: KpiMetricSourceFieldsProps) => {
  const form = Form.useFormInstance<KpiMetricSourceValues>()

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
          onChange={(code: string | undefined) => {
            const metric = metrics.find((m) => m.code === code)
            const isCurrent =
              !!current &&
              current.metricCode.toLowerCase() === code?.toLowerCase()
            form.setFieldsValue(
              samplingValues(
                isCurrent ? current.sampling : metric?.defaultSampling,
              ),
            )
            onMetricChange?.(metric)
          }}
        />
      </Item>
      {/* Shown for a metric that samples its items, or a KPI that already
          has a sampling while the metrics have not loaded, so it is kept. */}
      <Item
        noStyle
        shouldUpdate={(prev, next) =>
          prev.metricCode !== next.metricCode ||
          prev.samplePercentile !== next.samplePercentile
        }
      >
        {({ getFieldValue }) => {
          const metric = metrics.find(
            (m) => m.code === getFieldValue('metricCode'),
          )
          if (!metric?.defaultSampling && !getFieldValue('sampleStatistic'))
            return null
          const trims = (getFieldValue('samplePercentile') ?? 100) < 100
          return (
            <Flex gap={12} wrap align="flex-start">
              <Item
                label="Statistic"
                name="sampleStatistic"
                rules={[{ required: true, message: 'A statistic is required' }]}
                tooltip="Average is the mean of the items, which a few slow items pull up. Median is the middle item, which they barely move."
                style={{ flex: '1 1 140px' }}
              >
                <Select
                  options={[
                    { value: KpiSampleStatistic.Average, label: 'Average' },
                    { value: KpiSampleStatistic.Median, label: 'Median' },
                  ]}
                />
              </Item>
              <Item
                label="Percentile"
                name="samplePercentile"
                rules={[
                  { required: true, message: 'A percentile is required' },
                ]}
                tooltip="Percentage of items included after outliers are removed, as on the cycle time report. 100% includes every item."
                style={{ flex: '1 1 110px' }}
              >
                <InputNumber
                  min={1}
                  max={100}
                  precision={0}
                  suffix="%"
                  style={{ width: '100%' }}
                />
              </Item>
              <Item
                label="Outliers"
                name="sampleOutlierMethod"
                rules={[
                  { required: true, message: 'An outlier method is required' },
                ]}
                tooltip="Below 100%: Balanced trims the fastest and slowest items equally; Forecasting trims only the slowest."
                style={{ flex: '1 1 140px' }}
              >
                <Select
                  disabled={!trims}
                  options={[
                    { value: KpiOutlierMethod.Balanced, label: 'Balanced' },
                    {
                      value: KpiOutlierMethod.Forecasting,
                      label: 'Forecasting',
                    },
                  ]}
                />
              </Item>
            </Flex>
          )
        }}
      </Item>
      <Flex gap={12} wrap align="flex-start">
        <Item
          label="Take a value"
          tooltip="How often Wayd computes a value. A weekly value runs through the end of the chosen weekday, a monthly value through the end of the month's last day."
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
                label="Through the end of"
                tooltip="Each value runs through the end of this day. It is taken once the day is over and recomputed until it settles, so work finished late in the day still counts."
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
