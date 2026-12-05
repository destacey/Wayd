import dayjs from 'dayjs'
import {
  isOutsideBackfillRange,
  metricErrorsOnField,
} from './kpi-metric-source-fields'

describe('isOutsideBackfillRange', () => {
  const today = dayjs('2026-11-29')
  const anchor = dayjs('2026-02-16')

  it('refuses a day before the anchor', () => {
    // Act
    const outside = isOutsideBackfillRange(dayjs('2026-02-15'), anchor, today)

    // Assert
    expect(outside).toBe(true)
  })

  it('accepts the anchor itself and today, leaving the server to judge which days are over', () => {
    // Act
    const atAnchor = isOutsideBackfillRange(anchor, anchor, today)
    const onToday = isOutsideBackfillRange(today, anchor, today)

    // Assert
    expect(atAnchor).toBe(false)
    expect(onToday).toBe(false)
  })

  it('refuses a day after today', () => {
    // Act
    const outside = isOutsideBackfillRange(dayjs('2026-11-30'), anchor, today)

    // Assert
    expect(outside).toBe(true)
  })

  it('takes any past day when there is no anchor', () => {
    // Act
    const outside = isOutsideBackfillRange(
      dayjs('2020-01-01'),
      undefined,
      today,
    )

    // Assert
    expect(outside).toBe(false)
  })
})

describe('metricErrorsOnField', () => {
  it("puts the metric's parts on their fields", () => {
    // Act
    const fields = [
      'Metric.MetricCode',
      'metric.frequency',
      'metric.weekday',
      'Name',
    ].map(metricErrorsOnField)

    // Assert
    expect(fields).toEqual(['metricCode', 'frequency', 'weekday', undefined])
  })
})
