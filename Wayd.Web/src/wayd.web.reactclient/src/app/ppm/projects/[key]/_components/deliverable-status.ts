import { ProjectDeliverableDto } from '@/src/services/api/wayd.schemas'
import { CalendarDate, compareCalendarDates } from '@/src/utils/calendar-date'

/** Still open on `today`, and past its target date. */
export const isOverdue = (
  deliverable: ProjectDeliverableDto,
  today: CalendarDate,
) =>
  deliverable.isOpen &&
  !!deliverable.targetDate &&
  compareCalendarDates(deliverable.targetDate, today) < 0
