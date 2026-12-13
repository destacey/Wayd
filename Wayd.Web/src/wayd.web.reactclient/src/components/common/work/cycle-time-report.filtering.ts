import { WorkItemListDto } from '@/src/services/api/wayd.schemas'

export type CycleTimeOutlierMethod = 'Balanced' | 'Forecasting'

export type CycleTimeStatistic = 'Average' | 'Median'

/**
 * The average or median of `values`; 0 for none. A cycle time KPI takes the
 * same statistic on the server (`CycleTimes.Sample`).
 */
export const cycleTimeStatistic = (
  values: number[],
  statistic: CycleTimeStatistic,
): number => {
  if (values.length === 0) return 0
  if (statistic === 'Average')
    return values.reduce((sum, value) => sum + value, 0) / values.length

  const sorted = [...values].sort((a, b) => a - b)
  const middle = Math.floor(sorted.length / 2)
  return sorted.length % 2 === 1
    ? sorted[middle]
    : (sorted[middle - 1] + sorted[middle]) / 2
}

export const getCycleTimeWorkItems = (
  workItemsData: WorkItemListDto[] | undefined,
): WorkItemListDto[] =>
  workItemsData?.filter((item) => item.cycleTime != null) ?? []

export const normalizePercentile = (percentile: number): number =>
  Math.max(0, Math.min(100, percentile)) / 100

export const sortCycleTimeWorkItems = (
  cycleTimeItems: WorkItemListDto[],
): WorkItemListDto[] =>
  [...cycleTimeItems].sort((a, b) => (a.cycleTime || 0) - (b.cycleTime || 0))

// Both trims work in whole percents and integers, as a cycle time KPI does on
// the server (`CycleTimes.Trim`), so the two keep the same items: in floating
// point, 80% of 10 items would trim none instead of one from each end.
const wholePercent = (percentile: number) => Math.round(percentile * 100)

export const applyBalancedPercentileFilter = (
  sortedItems: WorkItemListDto[],
  percentile: number,
): WorkItemListDto[] => {
  const n = sortedItems.length
  const trimmed = Math.floor((n * (100 - wholePercent(percentile))) / 200)
  return sortedItems.slice(trimmed, n - trimmed)
}

export const applyForecastingPercentileFilter = (
  sortedItems: WorkItemListDto[],
  percentile: number,
): WorkItemListDto[] => {
  const n = sortedItems.length
  const cutoffIndex = Math.ceil((n * wholePercent(percentile)) / 100)
  return sortedItems.slice(0, cutoffIndex)
}

export const filterCycleTimeWorkItems = (
  workItemsData: WorkItemListDto[] | undefined,
  percentile: number,
  method: CycleTimeOutlierMethod,
): WorkItemListDto[] => {
  const cycleTimeItems = getCycleTimeWorkItems(workItemsData)
  if (cycleTimeItems.length === 0) {
    return []
  }

  const normalizedPercentile = normalizePercentile(percentile)
  if (normalizedPercentile === 1) {
    return cycleTimeItems
  }
  if (normalizedPercentile === 0) {
    return []
  }

  const sorted = sortCycleTimeWorkItems(cycleTimeItems)

  if (method === 'Balanced') {
    return applyBalancedPercentileFilter(sorted, normalizedPercentile)
  }

  return applyForecastingPercentileFilter(sorted, normalizedPercentile)
}
