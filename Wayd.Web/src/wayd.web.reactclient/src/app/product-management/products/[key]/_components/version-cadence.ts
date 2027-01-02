import { VersionDto } from '@/src/services/api/wayd.schemas'
import { type CalendarDate, parseCalendarDate } from '@/src/utils/calendar-date'
import dayjs from 'dayjs'

/**
 * How many of these versions shipped within the last `days` before `today`.
 *
 * Counted on the released date, so a version planned or cut but not yet shipped does not — cadence
 * is about what reached people, not what was intended to.
 *
 * The window is inclusive of its first day: a version shipped exactly `days` ago counts, because a
 * reader asking for ninety days means the last ninety days rather than eighty-nine.
 */
export const countReleasedWithin = (
  versions: VersionDto[] | undefined,
  days: number,
  today: CalendarDate,
): number => {
  const windowStart = parseCalendarDate(today).subtract(days, 'day')

  return (versions ?? []).filter(
    (version) =>
      version.releasedAt &&
      !dayjs(version.releasedAt).startOf('day').isBefore(windowStart),
  ).length
}
