import { asCalendarDate, CalendarDate } from '@/src/utils/calendar-date'
import {
  cycleTime,
  metricSet,
} from '@/src/components/common/metrics/metric-set/test-data'
import {
  cycleTimeReportStartParams,
  mergeCycleTimeReportStarts,
  parseCycleTimeReportStart,
  teamCycleTimeStart,
} from './cycle-time-report.start'

const read = (params: Record<string, string>) =>
  parseCycleTimeReportStart(new URLSearchParams(params))

describe('cycle time report start', () => {
  it('reads back the start a link was made with', () => {
    // Arrange
    const start = {
      range: [asCalendarDate('2026-11-21'), asCalendarDate('2026-12-20')] as [
        ReturnType<typeof asCalendarDate>,
        ReturnType<typeof asCalendarDate>,
      ],
      statistic: 'Median' as const,
      percentile: 85,
      outlierMethod: 'Forecasting' as const,
    }

    // Act
    const parsed = read(cycleTimeReportStartParams(start))

    // Assert
    expect(parsed).toEqual(start)
  })

  it('is undefined for a link that asks for nothing', () => {
    // Act
    const parsed = read({ section: 'cycle-time-report' })

    // Assert
    expect(parsed).toBeUndefined()
  })

  it('ignores what is not well formed', () => {
    // Act
    const parsed = read({
      from: '2026-12-20',
      to: '2026-11-21',
      statistic: 'Mode',
      percentile: '150',
      outliers: 'Both',
    })

    // Assert
    expect(parsed).toBeUndefined()
  })

  it('reads a sampling without a range', () => {
    // Act
    const parsed = read({ statistic: 'Median', from: 'not-a-date' })

    // Assert
    expect(parsed).toEqual({
      range: undefined,
      statistic: 'Median',
      percentile: undefined,
      outlierMethod: undefined,
    })
  })
})

describe('teamCycleTimeStart', () => {
  const today = asCalendarDate('2026-12-20')

  it("starts on the team's cycle time window and sampling", () => {
    // Arrange
    const set = metricSet({
      metrics: [
        cycleTime({
          window: { length: 30, unit: 'Days' },
          sampling: {
            statistic: 'Median',
            percentile: 85,
            outlierMethod: 'Forecasting',
          },
        }),
      ],
    })

    // Act
    const start = teamCycleTimeStart(set, today)

    // Assert
    expect(start).toEqual({
      range: [asCalendarDate('2026-11-21'), today],
      statistic: 'Median',
      percentile: 85,
      outlierMethod: 'Forecasting',
    })
  })

  it("starts on the metric's defaults when the set leaves cycle time out", () => {
    // Arrange
    const { code, name, description, kind, unit, windowSetting } = cycleTime()
    const set = metricSet({
      metrics: [],
      available: [
        {
          code,
          name,
          description,
          kind,
          unit,
          windowSetting: { ...windowSetting!, defaultLength: 60 },
          defaultSampling: {
            statistic: 'Median',
            percentile: 90,
            outlierMethod: 'Balanced',
          },
        },
      ],
    })

    // Act
    const start = teamCycleTimeStart(set, today)

    // Assert
    expect(start).toEqual({
      range: [asCalendarDate('2026-10-22'), today],
      statistic: 'Median',
      percentile: 90,
      outlierMethod: 'Balanced',
    })
  })

  it('leaves the range to the API when the day is unknown', () => {
    // Arrange
    const set = metricSet({ metrics: [cycleTime()] })

    // Act
    const start = teamCycleTimeStart(set, undefined)

    // Assert
    expect(start).toEqual({
      range: undefined,
      statistic: 'Average',
      percentile: 100,
      outlierMethod: 'Balanced',
    })
  })

  it('gives no range for a window counted in periods', () => {
    // Arrange
    const set = metricSet({
      metrics: [cycleTime({ window: { length: 6, unit: 'Periods' } })],
    })

    // Act
    const start = teamCycleTimeStart(set, today)

    // Assert
    expect(start?.range).toBeUndefined()
  })

  it('is undefined without a set', () => {
    // Act
    const start = teamCycleTimeStart(undefined, today)

    // Assert
    expect(start).toBeUndefined()
  })
})

describe('mergeCycleTimeReportStarts', () => {
  it('takes each setting from the link where it gives one', () => {
    // Arrange
    const range: [CalendarDate, CalendarDate] = [
      asCalendarDate('2026-11-21'),
      asCalendarDate('2026-12-20'),
    ]

    // Act
    const start = mergeCycleTimeReportStarts(
      { statistic: 'Average' },
      {
        range,
        statistic: 'Median',
        percentile: 85,
        outlierMethod: 'Forecasting',
      },
    )

    // Assert
    expect(start).toEqual({
      range,
      statistic: 'Average',
      percentile: 85,
      outlierMethod: 'Forecasting',
    })
  })

  it('is undefined when neither gives a start', () => {
    // Act
    const start = mergeCycleTimeReportStarts(undefined, undefined)

    // Assert
    expect(start).toBeUndefined()
  })
})
