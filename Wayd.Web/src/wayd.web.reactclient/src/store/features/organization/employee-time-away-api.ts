import {
  employeesChangeHolidayCalendar,
  employeesChangeTimeAway,
  employeesChangeWorkingDayHours,
  employeesGetTimeAway,
  employeesGetTimeAwayReasons,
  employeesRecordTimeAway,
  employeesRemoveTimeAway,
} from '@/src/services/api/employees'
import {
  ChangeEmployeeHolidayCalendarRequest,
  ChangeEmployeeWorkingDayHoursRequest,
  EmployeeTimeAwayDto,
  EmployeeTimeAwayEntryDto,
  EmployeeTimeAwayRequest,
  TimeAwayReasonDto,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'

export type { EmployeeTimeAwayDto, EmployeeTimeAwayEntryDto }

// Time away, a person's holidays and their working day change every team they
// are allocated to, and the sprint ideal line is weighed by who is there, so
// each change refetches every team's capacity and every sprint's burn and scope.
const invalidatedBy = (employeeId: string) => [
  { type: QueryTags.EmployeeTimeAway, id: employeeId },
  QueryTags.TeamCapacity,
  QueryTags.SprintBurn,
  QueryTags.SprintScope,
]

export const employeeTimeAwayApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getEmployeeTimeAway: builder.query<
      EmployeeTimeAwayDto,
      { employeeId: string }
    >({
      queryFn: ({ employeeId }) =>
        fromApi(() => employeesGetTimeAway(employeeId)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.EmployeeTimeAway, id: arg.employeeId },
      ],
    }),

    getTimeAwayReasons: builder.query<TimeAwayReasonDto[], void>({
      queryFn: () => fromApi(() => employeesGetTimeAwayReasons()),
      // The list only changes with a server release.
      keepUnusedDataFor: 60 * 60,
    }),

    recordEmployeeTimeAway: builder.mutation<
      string,
      { employeeId: string; request: EmployeeTimeAwayRequest }
    >({
      queryFn: ({ employeeId, request }) =>
        fromApi(() => employeesRecordTimeAway(employeeId, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        invalidatedBy(arg.employeeId),
      ),
    }),

    changeEmployeeTimeAway: builder.mutation<
      void,
      {
        employeeId: string
        timeAwayId: string
        request: EmployeeTimeAwayRequest
      }
    >({
      queryFn: ({ employeeId, timeAwayId, request }) =>
        fromApi(() => employeesChangeTimeAway(employeeId, timeAwayId, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        invalidatedBy(arg.employeeId),
      ),
    }),

    removeEmployeeTimeAway: builder.mutation<
      void,
      { employeeId: string; timeAwayId: string }
    >({
      queryFn: ({ employeeId, timeAwayId }) =>
        fromApi(() => employeesRemoveTimeAway(employeeId, timeAwayId)),
      invalidatesTags: unlessRefused((result, arg) =>
        invalidatedBy(arg.employeeId),
      ),
    }),

    changeEmployeeHolidayCalendar: builder.mutation<
      void,
      { employeeId: string; request: ChangeEmployeeHolidayCalendarRequest }
    >({
      queryFn: ({ employeeId, request }) =>
        fromApi(() => employeesChangeHolidayCalendar(employeeId, request)),
      // A calendar's detail page counts the employees who take it.
      invalidatesTags: unlessRefused((result, arg) => [
        ...invalidatedBy(arg.employeeId),
        QueryTags.HolidayCalendar,
      ]),
    }),

    changeEmployeeWorkingDayHours: builder.mutation<
      void,
      { employeeId: string; request: ChangeEmployeeWorkingDayHoursRequest }
    >({
      queryFn: ({ employeeId, request }) =>
        fromApi(() => employeesChangeWorkingDayHours(employeeId, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        invalidatedBy(arg.employeeId),
      ),
    }),
  }),
})

export const {
  useGetEmployeeTimeAwayQuery,
  useGetTimeAwayReasonsQuery,
  useRecordEmployeeTimeAwayMutation,
  useChangeEmployeeTimeAwayMutation,
  useRemoveEmployeeTimeAwayMutation,
  useChangeEmployeeHolidayCalendarMutation,
  useChangeEmployeeWorkingDayHoursMutation,
} = employeeTimeAwayApi
