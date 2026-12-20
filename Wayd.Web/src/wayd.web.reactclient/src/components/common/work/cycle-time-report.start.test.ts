import { asCalendarDate } from '@/src/utils/calendar-date'
import {
  cycleTimeReportStartParams,
  parseCycleTimeReportStart,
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
