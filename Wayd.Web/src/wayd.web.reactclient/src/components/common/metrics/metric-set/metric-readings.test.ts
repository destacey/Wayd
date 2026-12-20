import {
  metricReading,
  readingDetail,
  samplingText,
  windowText,
} from './metric-readings'
import { cycleTime, setMetric } from './test-data'

describe('metricReading', () => {
  it('shows a ratio as a whole percentage', () => {
    // Arrange
    const metric = setMetric({ kind: 'Ratio' })

    // Act
    const reading = metricReading(metric, { code: metric.code, value: 0.876 })

    // Assert
    expect(reading).toEqual({ value: 87.6, precision: 0, suffix: '%' })
  })

  it('shows a duration in days to one decimal', () => {
    // Act
    const reading = metricReading(cycleTime(), { code: 'c', value: 4.25 })

    // Assert
    expect(reading).toEqual({ value: 4.25, precision: 1, suffix: 'days' })
  })

  it('shows an average over sprints whole, as its report does', () => {
    // Act
    const reading = metricReading(setMetric(), {
      code: 'v',
      value: 17.6,
      sizingMethod: 'StoryPoints',
    })

    // Assert
    expect(reading).toEqual({
      value: 17.6,
      precision: 0,
      suffix: 'story points',
    })
  })

  it.each([
    [21, 'StoryPoints' as const, 0, 'story points'],
    [7.5, 'Effort' as const, 1, 'effort'],
    [1, 'StoryPoints' as const, 0, 'story point'],
    [1, 'Count' as const, 0, 'work item'],
  ])(
    'shows %s in the sizing method it was computed in',
    (value, sizingMethod, precision, suffix) => {
      // Arrange — an amount over days, not averaged over sprints
      const throughput = setMetric({
        code: 'work.team-throughput',
        windowSetting: {
          unit: 'Days',
          minLength: 7,
          maxLength: 365,
          defaultLength: 14,
          followsSprintWindow: false,
        },
      })

      // Act
      const reading = metricReading(throughput, {
        code: 'v',
        value,
        sizingMethod,
      })

      // Assert
      expect(reading).toEqual({ value, precision, suffix })
    },
  )

  it("gives the server's reason when there is no value", () => {
    // Act
    const reading = metricReading(setMetric(), {
      code: 'v',
      value: null,
      noValueReason: 'No sprint could be measured.',
    })

    // Assert
    expect(reading.value).toBeUndefined()
    expect(reading.noValueReason).toBe('No sprint could be measured.')
  })
})

describe('readingDetail', () => {
  it.each([
    [{ length: 90, unit: 'Days' as const }, 'sprints' as const, 'Last 90 days'],
    [{ length: 1, unit: 'Days' as const }, 'sprints' as const, 'Last 1 day'],
    [
      { length: 6, unit: 'Periods' as const },
      'periods' as const,
      'Last 6 periods',
    ],
    [null, 'sprints' as const, 'Now'],
  ])('reads %o over %s as "%s"', (window, noun, expected) => {
    // Act / Assert
    expect(windowText(window, noun)).toBe(expected)
  })

  it('leads with the sampling of a sampled metric', () => {
    // Arrange
    const metric = cycleTime({
      sampling: {
        statistic: 'Median',
        percentile: 85,
        outlierMethod: 'Forecasting',
      },
    })

    // Act / Assert
    expect(readingDetail(metric, 'sprints')).toBe(
      'Median, 85th percentile · Last 90 days',
    )
    expect(samplingText(null)).toBeUndefined()
  })
})
