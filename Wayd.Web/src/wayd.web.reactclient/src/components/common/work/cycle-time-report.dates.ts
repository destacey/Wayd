import { Dayjs } from 'dayjs'
import {
  CalendarDate,
  parseCalendarDate,
  toCalendarDate,
} from '@/src/utils/calendar-date'

/** Whether a picker day is after `today`, so can't end the done range. */
export const isAfterToday = (date: Dayjs, today: CalendarDate): boolean =>
  toCalendarDate(date) > today

/** The `days` before `today` through `today`, as picker values. */
export const lastDays = (today: CalendarDate, days: number): [Dayjs, Dayjs] => {
  const end = parseCalendarDate(today)
  return [end.subtract(days, 'day'), end]
}
