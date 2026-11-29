import dayjs from 'dayjs'
import { asCalendarDate } from '@/src/utils/calendar-date'
import { isAfterToday, lastDays } from './cycle-time-report.dates'

describe('cycle-time-report.dates', () => {
  const today = asCalendarDate('2026-11-29')

  describe('isAfterToday', () => {
    it('allows today', () => {
      // Act
      const result = isAfterToday(dayjs('2026-11-29'), today)

      // Assert
      expect(result).toBe(false)
    })

    it('allows a past day', () => {
      // Act
      const result = isAfterToday(dayjs('2026-11-01'), today)

      // Assert
      expect(result).toBe(false)
    })

    it('rejects a day after today', () => {
      // Act
      const result = isAfterToday(dayjs('2026-11-30'), today)

      // Assert
      expect(result).toBe(true)
    })
  })

  describe('lastDays', () => {
    it('ends today and starts the given days before', () => {
      // Act
      const [from, to] = lastDays(today, 90)

      // Assert
      expect(from.format('YYYY-MM-DD')).toBe('2026-08-31')
      expect(to.format('YYYY-MM-DD')).toBe('2026-11-29')
    })
  })
})
