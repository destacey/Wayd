import { TEAM_VELOCITY } from '@/src/components/common/metrics/metric-set/metric-readings'
import {
  MetricSetDto,
  MetricSetMetricDto,
  MetricWindowUnit,
} from '@/src/services/api/wayd.schemas'

/** The team predictability metric's code in the metric catalogue. */
export const TEAM_PREDICTABILITY = 'work.team-predictability'

/** The team say/do metric's code in the metric catalogue. */
export const TEAM_SAY_DO = 'work.team-say-do'

/** The URL search parameter a link opens the Sprint or Cadence Metrics report's window with. */
export const WINDOW_PARAM = 'window'

/** A reading's window as URL search parameters, so its card opens the report at it; none for a window not counted in periods. */
export const metricWindowStartParams = (
  metric: Pick<MetricSetMetricDto, 'window'>,
): Record<string, string> | undefined =>
  metric.window?.unit === MetricWindowUnit.Periods
    ? { [WINDOW_PARAM]: String(metric.window.length) }
    : undefined

/**
 * The window a link asked for, read only when it is a whole number the report
 * accepts, since anyone can edit a URL.
 */
export const parseMetricWindowStart = (
  params: { get: (name: string) => string | null },
  min: number,
  max: number,
): number | undefined => {
  const raw = params.get(WINDOW_PARAM)
  if (!raw) return undefined
  const window = Number(raw)
  return Number.isInteger(window) && window >= min && window <= max
    ? window
    : undefined
}

// Undefined for a window that follows the organization's sprint window: the
// report then asks for no window, and the API keeps following it.
const readingWindow = (metric: MetricSetMetricDto): number | undefined =>
  metric.windowIsDefault && metric.windowSetting?.followsSprintWindow
    ? undefined
    : metric.window?.length

/**
 * The window the team's Sprint Metrics report starts on: the one its
 * velocity, predictability and say/do share; undefined, the organization's,
 * when they differ or the set has none of them.
 *
 * `velocityBySprints` is false for a team whose velocity is read over cadence
 * periods, whose window then says nothing about sprints.
 */
export const teamSprintWindowStart = (
  metricSet: MetricSetDto | undefined,
  velocityBySprints: boolean,
): number | undefined => {
  const readings = (metricSet?.metrics ?? []).filter(
    (m) =>
      m.applies &&
      m.window?.unit === MetricWindowUnit.Periods &&
      (m.code === TEAM_PREDICTABILITY ||
        m.code === TEAM_SAY_DO ||
        (m.code === TEAM_VELOCITY && velocityBySprints)),
  )
  if (readings.length === 0) return undefined
  const [first, ...rest] = readings.map(readingWindow)
  return rest.every((w) => w === first) ? first : undefined
}

/** The window the team's Cadence Metrics report starts on: its velocity's, or undefined for the organization's. */
export const teamCadenceWindowStart = (
  metricSet: MetricSetDto | undefined,
): number | undefined => {
  const velocity = metricSet?.metrics.find(
    (m) =>
      m.code === TEAM_VELOCITY &&
      m.applies &&
      m.window?.unit === MetricWindowUnit.Periods,
  )
  return velocity ? readingWindow(velocity) : undefined
}
