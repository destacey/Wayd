import dayjs from 'dayjs'
import {
  isOutsideBackfillRange,
  metricErrorsOnField,
  samplingDiffers,
  samplingValues,
  toMetricSourceRequest,
} from './kpi-metric-source-fields'
import {
  KpiOutlierMethod,
  KpiSampleStatistic,
  KpiSnapshotFrequency,
} from '@/src/services/api/wayd.schemas'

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

describe('toMetricSourceRequest', () => {
  it('sends the sampling for a metric that samples its items', () => {
    // Act
    const request = toMetricSourceRequest({
      metricCode: 'work.team-cycle-time',
      frequency: KpiSnapshotFrequency.Monthly,
      sampleStatistic: KpiSampleStatistic.Average,
      samplePercentile: 85,
      sampleOutlierMethod: KpiOutlierMethod.Forecasting,
    })

    // Assert
    expect(request?.sampling).toEqual({
      statistic: KpiSampleStatistic.Average,
      percentile: 85,
      outlierMethod: KpiOutlierMethod.Forecasting,
    })
  })

  it('sends no sampling for a metric that takes none', () => {
    // Act
    const request = toMetricSourceRequest({
      metricCode: 'work.something-else',
      frequency: KpiSnapshotFrequency.Monthly,
      ...samplingValues(undefined),
    })

    // Assert
    expect(request?.sampling).toBeUndefined()
  })
})

describe('samplingDiffers', () => {
  const sampling = {
    statistic: KpiSampleStatistic.Median,
    percentile: 100,
    outlierMethod: KpiOutlierMethod.Balanced,
  }

  it('is false for the same sampling', () => {
    // Act
    const differs = samplingDiffers(samplingValues(sampling), sampling)

    // Assert
    expect(differs).toBe(false)
  })

  it('is true when the statistic changed', () => {
    // Act
    const differs = samplingDiffers(
      {
        ...samplingValues(sampling),
        sampleStatistic: KpiSampleStatistic.Average,
      },
      sampling,
    )

    // Assert
    expect(differs).toBe(true)
  })
})
