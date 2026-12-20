import {
  MetricSetDto,
  MetricSetMetricDto,
} from '@/src/services/api/wayd.schemas'

/** A metric of a set, as the API returns it, with whatever the test changes. */
export const setMetric = (
  overrides: Partial<MetricSetMetricDto> = {},
): MetricSetMetricDto => ({
  code: 'work.team-velocity',
  name: 'Velocity',
  description: 'Work completed each sprint.',
  kind: 'Count',
  unit: { label: null, countsInSizing: true, followsSizing: true },
  showOnHome: true,
  applies: true,
  window: { length: 6, unit: 'Periods' },
  windowIsDefault: true,
  windowSetting: {
    unit: 'Periods',
    minLength: 3,
    maxLength: 12,
    defaultLength: 6,
    followsSprintWindow: true,
  },
  sampling: null,
  samplingIsDefault: true,
  defaultSampling: null,
  ...overrides,
})

export const cycleTime = (
  overrides: Partial<MetricSetMetricDto> = {},
): MetricSetMetricDto =>
  setMetric({
    code: 'work.team-cycle-time',
    name: 'Cycle Time',
    description: 'Days from activated to done.',
    kind: 'Duration',
    unit: { label: 'days', countsInSizing: false, followsSizing: false },
    window: { length: 90, unit: 'Days' },
    windowSetting: {
      unit: 'Days',
      minLength: 7,
      maxLength: 365,
      defaultLength: 90,
      followsSprintWindow: false,
    },
    sampling: {
      statistic: 'Average',
      percentile: 100,
      outlierMethod: 'Balanced',
    },
    defaultSampling: {
      statistic: 'Average',
      percentile: 100,
      outlierMethod: 'Balanced',
    },
    ...overrides,
  })

/** A team's set, as the API returns it. */
export const metricSet = (
  overrides: Partial<MetricSetDto> = {},
): MetricSetDto => ({
  subjectType: 'organization.team',
  subjectId: 'team-1',
  name: 'Platform Core',
  code: 'PC',
  canManage: true,
  isDefault: true,
  metrics: [setMetric(), cycleTime()],
  available: [
    {
      code: 'work.team-throughput',
      name: 'Throughput',
      description: 'Items finished.',
      kind: 'Count',
      unit: { label: null, countsInSizing: true, followsSizing: true },
      windowSetting: {
        unit: 'Days',
        minLength: 7,
        maxLength: 365,
        defaultLength: 14,
        followsSprintWindow: false,
      },
      defaultSampling: null,
    },
  ],
  ...overrides,
})
