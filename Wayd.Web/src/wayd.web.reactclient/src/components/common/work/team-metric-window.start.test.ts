import {
  MetricSetDto,
  MetricSetMetricDto,
} from '@/src/services/api/wayd.schemas'
import {
  metricWindowStartParams,
  parseMetricWindowStart,
  teamCadenceWindowStart,
  teamSprintWindowStart,
} from './team-metric-window.start'

const reading = (
  code: string,
  overrides: Partial<MetricSetMetricDto> = {},
): MetricSetMetricDto => ({
  code,
  name: code,
  description: '',
  kind: 'Count',
  unit: { label: null, countsInSizing: true, followsSizing: true },
  showOnHome: false,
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
  ...overrides,
})

const chosen = (length: number) => ({
  window: { length, unit: 'Periods' as const },
  windowIsDefault: false,
})

const metricSet = (...metrics: MetricSetMetricDto[]): MetricSetDto => ({
  subjectType: 'organization.team',
  subjectId: 'team-1',
  name: 'Platform Core',
  canManage: false,
  isDefault: false,
  metrics,
  available: [],
})

const params = (values: Record<string, string>) => ({
  get: (name: string) => values[name] ?? null,
})

describe('metricWindowStartParams', () => {
  it('gives a window counted in periods as the window parameter', () => {
    // Act
    const result = metricWindowStartParams(reading('work.team-velocity'))

    // Assert
    expect(result).toEqual({ window: '6' })
  })

  it('gives nothing for a window counted in days', () => {
    // Act
    const result = metricWindowStartParams({
      window: { length: 30, unit: 'Days' },
    })

    // Assert
    expect(result).toBeUndefined()
  })
})

describe('parseMetricWindowStart', () => {
  it('reads a whole number within the bounds', () => {
    // Act
    const result = parseMetricWindowStart(params({ window: '4' }), 3, 12)

    // Assert
    expect(result).toBe(4)
  })

  it.each(['2', '13', '4.5', 'six', ''])('ignores %j', (value) => {
    // Act
    const result = parseMetricWindowStart(params({ window: value }), 3, 12)

    // Assert
    expect(result).toBeUndefined()
  })
})

describe('teamSprintWindowStart', () => {
  it('starts on the window the three sprint metrics share', () => {
    // Arrange
    const set = metricSet(
      reading('work.team-velocity', chosen(4)),
      reading('work.team-predictability', chosen(4)),
      reading('work.team-say-do', chosen(4)),
    )

    // Act
    const result = teamSprintWindowStart(set, true)

    // Assert
    expect(result).toBe(4)
  })

  it("starts on the organization's window when they differ", () => {
    // Arrange
    const set = metricSet(
      reading('work.team-velocity', chosen(3)),
      reading('work.team-predictability', chosen(4)),
    )

    // Act
    const result = teamSprintWindowStart(set, true)

    // Assert
    expect(result).toBeUndefined()
  })

  it("keeps following the organization's window when the metrics do", () => {
    // Arrange
    const set = metricSet(
      reading('work.team-velocity'),
      reading('work.team-predictability'),
    )

    // Act
    const result = teamSprintWindowStart(set, true)

    // Assert
    expect(result).toBeUndefined()
  })

  it('treats one metric following the organization and another chosen as differing', () => {
    // Arrange
    const set = metricSet(
      reading('work.team-velocity'),
      reading('work.team-say-do', chosen(6)),
    )

    // Act
    const result = teamSprintWindowStart(set, true)

    // Assert
    expect(result).toBeUndefined()
  })

  it('leaves out velocity read over cadence periods', () => {
    // Arrange
    const set = metricSet(
      reading('work.team-velocity', chosen(10)),
      reading('work.team-say-do', chosen(5)),
    )

    // Act
    const result = teamSprintWindowStart(set, false)

    // Assert
    expect(result).toBe(5)
  })

  it('leaves out a metric that no longer applies and metrics that are not sprint metrics', () => {
    // Arrange
    const set = metricSet(
      reading('work.team-predictability', { ...chosen(8), applies: false }),
      reading('work.team-throughput', chosen(9)),
      reading('work.team-say-do', chosen(5)),
    )

    // Act
    const result = teamSprintWindowStart(set, true)

    // Assert
    expect(result).toBe(5)
  })

  it("starts on the organization's window for a set without them, or none", () => {
    // Act / Assert
    expect(teamSprintWindowStart(metricSet(), true)).toBeUndefined()
    expect(teamSprintWindowStart(undefined, true)).toBeUndefined()
  })
})

describe('teamCadenceWindowStart', () => {
  it("starts on the velocity metric's chosen window", () => {
    // Act
    const result = teamCadenceWindowStart(
      metricSet(reading('work.team-velocity', chosen(9))),
    )

    // Assert
    expect(result).toBe(9)
  })

  it("keeps following the organization's window while velocity does", () => {
    // Act
    const result = teamCadenceWindowStart(
      metricSet(reading('work.team-velocity')),
    )

    // Assert
    expect(result).toBeUndefined()
  })

  it("starts on the organization's window without a velocity metric", () => {
    // Act
    const result = teamCadenceWindowStart(
      metricSet(reading('work.team-say-do', chosen(4))),
    )

    // Assert
    expect(result).toBeUndefined()
  })
})
