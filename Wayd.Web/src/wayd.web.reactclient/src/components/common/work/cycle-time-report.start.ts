import { asCalendarDate } from '@/src/utils/calendar-date'
import type { CycleTimeReportStart } from './cycle-time-report'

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
