import {
  KpiMetricKind,
  KpiSampleStatistic,
  KpiSamplingDto,
  MetricSetMetricDto,
  MetricValueDto,
  MetricWindowDto,
  MetricWindowUnit,
} from '@/src/services/api/wayd.schemas'
import { sizingMethodMeasure } from '@/src/utils'

/** A team's velocity, whose window counts sprints or cadence periods as the team works. */
export const TEAM_VELOCITY = 'work.team-velocity'

/** What a window's periods are called on the record: a Scrum team's sprints, a Kanban team's cadence periods. */
export type PeriodNoun = 'sprints' | 'periods'

/** A metric's value as a card shows it, or why there is none. */
export interface MetricReading {
  /** The number to show; undefined when there is no value. */
  value?: number
  /** Decimal places to show `value` with. */
  precision: number
  /** The unit after the number, such as "%", "days" or "story points". */
  suffix?: string
  /** Why there is no value, from the server; undefined when there is one. */
  noValueReason?: string
}

const ordinal = (n: number) => {
  const tens = n % 100
  if (tens >= 11 && tens <= 13) return `${n}th`
  return `${n}${['th', 'st', 'nd', 'rd'][n % 10] ?? 'th'}`
}

/** The span a window covers, for reading under a value: "Last 90 days", "Last 7 sprints". */
export const windowText = (
  window: MetricWindowDto | null | undefined,
  periodNoun: PeriodNoun,
): string => {
  if (!window) return 'Now'
  const noun =
    window.unit === MetricWindowUnit.Days
      ? window.length === 1
        ? 'day'
        : 'days'
      : window.length === 1
        ? periodNoun.slice(0, -1)
        : periodNoun
  return `Last ${window.length} ${noun}`
}

/** How a sampled metric reduces its items, such as "Median" or "Average, 85th percentile". */
export const samplingText = (
  sampling: KpiSamplingDto | null | undefined,
): string | undefined => {
  if (!sampling) return undefined
  const statistic =
    sampling.statistic === KpiSampleStatistic.Median ? 'Median' : 'Average'
  return sampling.percentile < 100
    ? `${statistic}, ${ordinal(sampling.percentile)} percentile`
    : statistic
}

/** What a card says under its value: the window, and for a sampled metric its sampling. */
export const readingDetail = (
  metric: MetricSetMetricDto,
  periodNoun: PeriodNoun,
): string =>
  [samplingText(metric.sampling), windowText(metric.window, periodNoun)]
    .filter(Boolean)
    .join(' · ')

/** A counted unit for exactly one: "1 story point", "1 work item". */
const unitFor = (unit: string, shown: number) =>
  shown === 1 && (unit === 'story points' || unit === 'work items')
    ? unit.slice(0, -1)
    : unit

/**
 * A metric's value in the unit it is read in: a ratio as a whole percentage, a
 * duration in days to one decimal, an amount in the sizing method it was
 * computed in. An average over sprints or periods, such as velocity, is shown
 * whole, as its report shows it; any other amount is whole when it is whole.
 */
export const metricReading = (
  metric: MetricSetMetricDto,
  value: MetricValueDto | undefined,
): MetricReading => {
  if (value?.value == null)
    return { precision: 0, noValueReason: value?.noValueReason ?? undefined }

  if (metric.kind === KpiMetricKind.Ratio)
    return { value: value.value * 100, precision: 0, suffix: '%' }

  if (metric.kind === KpiMetricKind.Duration)
    return {
      value: value.value,
      precision: 1,
      suffix: metric.unit.label ?? 'days',
    }

  const precision =
    metric.windowSetting?.unit === MetricWindowUnit.Periods ||
    Number.isInteger(value.value)
      ? 0
      : 1
  const shown = Number(value.value.toFixed(precision))
  const unit =
    metric.unit.countsInSizing && value.sizingMethod
      ? sizingMethodMeasure(value.sizingMethod)
      : metric.unit.label
  return {
    value: value.value,
    precision,
    suffix: unit ? unitFor(unit, shown) : undefined,
  }
}
