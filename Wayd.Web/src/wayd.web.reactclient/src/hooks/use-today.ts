import { type CalendarDate, todayInZone } from '@/src/utils/calendar-date'
import { useNow } from './use-now'

/**
 * Today in `timeZone`, an IANA id such as a team's, or the viewer's today when absent. It moves to the new
 * day within a minute of midnight there, so keep a range the user is looking at in state, not derived from it.
 */
export const useToday = (timeZone: string | undefined): CalendarDate =>
  todayInZone(timeZone, useNow())
