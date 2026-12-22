import {
  addCalendarDays,
  asCalendarDate,
  CalendarDate,
} from '@/src/utils/calendar-date'
import {
  KpiSamplingDto,
  MetricSetDto,
  MetricWindowDto,
  MetricWindowUnit,
} from '@/src/services/api/wayd.schemas'
import type { CycleTimeReportStart } from './cycle-time-report'

/** The team cycle time metric's code in the metric catalogue. */
export const TEAM_CYCLE_TIME = 'work.team-cycle-time'

const statistics = ['Average', 'Median'] as const
const outlierMethods = ['Balanced', 'Forecasting'] as const

const oneOf = <T extends string>(
  values: readonly T[],
  value: string | null,
): T | undefined => values.find((v) => v === value)

const calendarDate = (value: string | null) => {
  if (!value) return undefined
  try {
    return asCalendarDate(value)
  } catch {
    return undefined
  }
}

/** The URL search parameters a link opens the report with. */
export const CYCLE_TIME_REPORT_START_PARAMS = [
  'from',
  'to',
  'statistic',
  'percentile',
  'outliers',
] as const

/** A start as URL search parameters, so a link can open the report at it. */
export const cycleTimeReportStartParams = (
  start: CycleTimeReportStart,
): Record<string, string> => {
  const params: Record<string, string> = {}
  if (start.range) {
    params.from = start.range[0]
    params.to = start.range[1]
  }
  if (start.statistic) params.statistic = start.statistic
  if (start.percentile !== undefined)
    params.percentile = String(start.percentile)
  if (start.outlierMethod) params.outliers = start.outlierMethod
  return params
}

/**
 * The start a link asked for, reading only what is well formed, since anyone
 * can edit a URL; undefined when it asked for nothing.
 */
export const parseCycleTimeReportStart = (params: {
  get: (name: string) => string | null
}): CycleTimeReportStart | undefined => {
  const from = calendarDate(params.get('from'))
  const to = calendarDate(params.get('to'))
  const percentile = Number(params.get('percentile'))
  const start: CycleTimeReportStart = {
    range: from && to && from <= to ? [from, to] : undefined,
    statistic: oneOf(statistics, params.get('statistic')),
    percentile:
      Number.isInteger(percentile) && percentile >= 1 && percentile <= 100
        ? percentile
        : undefined,
    outlierMethod: oneOf(outlierMethods, params.get('outliers')),
  }
  return Object.values(start).some((v) => v !== undefined) ? start : undefined
}

/**
 * The start for a cycle time reading: its window as the done range ending
 * today, and its sampling. A window counted in periods gives no range.
 *
 * `today` is undefined when only the API knows the day, as for a team with no
 * time zone, which counts in the system zone: the browser's today can be a
 * day past it, a range the API refuses. The API then chooses the range.
 */
export const cycleTimeReadingStart = (
  reading: {
    window?: MetricWindowDto | null
    sampling?: KpiSamplingDto | null
  },
  today: CalendarDate | undefined,
): CycleTimeReportStart => ({
  range:
    today && reading.window?.unit === MetricWindowUnit.Days
      ? [addCalendarDays(today, 1 - reading.window.length), today]
      : undefined,
  statistic: reading.sampling?.statistic,
  percentile: reading.sampling?.percentile,
  outlierMethod: reading.sampling?.outlierMethod,
})

/**
 * The start a team's report opens at: its cycle time metric as its set reads
 * it, or the metric's own defaults when the set leaves cycle time out.
 */
export const teamCycleTimeStart = (
  metricSet: MetricSetDto | undefined,
  today: CalendarDate | undefined,
): CycleTimeReportStart | undefined => {
  const metric = metricSet?.metrics.find((m) => m.code === TEAM_CYCLE_TIME)
  if (metric) return cycleTimeReadingStart(metric, today)

  const option = metricSet?.available.find((m) => m.code === TEAM_CYCLE_TIME)
  if (!option) return undefined
  const setting = option.windowSetting
  return cycleTimeReadingStart(
    {
      window: setting && { length: setting.defaultLength, unit: setting.unit },
      sampling: option.defaultSampling,
    },
    today,
  )
}

/** Each setting from the link where it gives one, otherwise from the fallback. */
export const mergeCycleTimeReportStarts = (
  link: CycleTimeReportStart | undefined,
  fallback: CycleTimeReportStart | undefined,
): CycleTimeReportStart | undefined =>
  link || fallback
    ? {
        range: link?.range ?? fallback?.range,
        statistic: link?.statistic ?? fallback?.statistic,
        percentile: link?.percentile ?? fallback?.percentile,
        outlierMethod: link?.outlierMethod ?? fallback?.outlierMethod,
      }
    : undefined
