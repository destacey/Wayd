import type { BaseOptionType } from 'antd/es/select'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  employeesActivate,
  employeesDelete,
  employeesGetActivities,
  employeesGetDirectReports,
  employeesGetEmployee,
  employeesGetEmployeeCycleTimeWorkItems,
  employeesGetEmployeeWorkItems,
  employeesGetEmployeeWorkSummary,
  employeesGetList,
  employeesRelease,
} from '@/src/services/api/employees'
import {
  CycleTimeWorkItemsDto,
  EmployeeDetailsDto,
  EmployeeListDto,
  EmployeeWorkSummaryDto,
  PagedResponseOfActivityLogDto,
  WorkItemListDto,
  StatusCategory,
} from '@/src/services/api/wayd.schemas'
import type { CalendarDate } from '@/src/utils'

export const employeeApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getEmployees: builder.query<EmployeeListDto[], boolean | undefined>({
      queryFn: (includeInactive) =>
        fromApi(async () => {
          const employees = await employeesGetList({
            includeInactive: includeInactive,
          })
          return employees.sort((a, b) =>
            a.displayName.localeCompare(b.displayName),
          )
        }),
      providesTags: () => [
        QueryTags.Employee,
        { type: QueryTags.Employee, id: 'LIST' },
      ],
    }),
    getEmployee: builder.query<EmployeeDetailsDto, number>({
      queryFn: (key) => fromApi(() => employeesGetEmployee(key.toString())),
      providesTags: (result, error, arg) => [
        { type: QueryTags.Employee, id: arg },
      ],
    }),
    // The endpoint takes an id or a key; this is the id-keyed sibling of
    // getEmployee, for callers holding a Guid — SignalR presence and the
    // navigation DTOs carry ids rather than keys.
    getEmployeeById: builder.query<EmployeeDetailsDto, string>({
      queryFn: (id) => fromApi(() => employeesGetEmployee(id)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.Employee, id: arg },
      ],
    }),
    getDirectReports: builder.query<EmployeeListDto[], string>({
      queryFn: (employeeId) =>
        fromApi(() => employeesGetDirectReports(employeeId)),
      // Tagged against the manager's own record: a reporting-line change
      // invalidates the employee it was made on, which refreshes this list.
      providesTags: (result, error, arg) => [
        { type: QueryTags.Employee, id: `${arg}-direct-reports` },
      ],
    }),
    /** The employee's assigned work items that are Proposed or Active. */
    getEmployeeOpenWorkItems: builder.query<WorkItemListDto[], string>({
      queryFn: (employeeId) =>
        fromApi(() =>
          employeesGetEmployeeWorkItems(employeeId, {
            statusCategories: [StatusCategory.Proposed, StatusCategory.Active],
          }),
        ),
      providesTags: (result, error, employeeId) => [
        QueryTags.EmployeeWorkItems,
        { type: QueryTags.EmployeeWorkItems, id: `${employeeId}-open` },
      ],
      // The summary loads at another time; the list's length is the newer figure.
      onQueryStarted: (employeeId, { dispatch, queryFulfilled }) =>
        queryFulfilled.then(
          ({ data }) =>
            void dispatch(
              employeeApi.util.updateQueryData(
                'getEmployeeWorkSummary',
                employeeId,
                (summary) => {
                  summary.openWorkItemsCount = data.length
                },
              ),
            ),
          () => undefined,
        ),
    }),
    /** An employee's open work item count and recent cycle time, without loading the work items. */
    getEmployeeWorkSummary: builder.query<EmployeeWorkSummaryDto, string>({
      queryFn: (employeeId) =>
        fromApi(() => employeesGetEmployeeWorkSummary(employeeId)),
      providesTags: (result, error, employeeId) => [
        QueryTags.EmployeeWorkItems,
        { type: QueryTags.EmployeeWorkItems, id: `${employeeId}-summary` },
      ],
      // A cached list of another length is out of date, so it is dropped, or
      // read again if it is on screen.
      onQueryStarted: (employeeId, { dispatch, getState, queryFulfilled }) =>
        queryFulfilled.then(
          ({ data: summary }) => {
            const list =
              employeeApi.endpoints.getEmployeeOpenWorkItems.select(employeeId)(
                getState(),
              ).data
            if (list && list.length !== summary.openWorkItemsCount)
              dispatch(
                employeeApi.util.invalidateTags([
                  {
                    type: QueryTags.EmployeeWorkItems,
                    id: `${employeeId}-open`,
                  },
                ]),
              )
          },
          () => undefined,
        ),
    }),
    getEmployeeCycleTimeWorkItems: builder.query<
      CycleTimeWorkItemsDto,
      {
        employeeId: string
        /** First day, in the system time zone; with `to` left out too, the API picks the default range. */
        from?: CalendarDate
        /** Last day, included, in the system time zone. */
        to?: CalendarDate
      }
    >({
      queryFn: ({ employeeId, from, to }) =>
        fromApi(() =>
          employeesGetEmployeeCycleTimeWorkItems(employeeId, { from, to }),
        ),
      providesTags: (result, error, arg) => [
        QueryTags.EmployeeWorkItems,
        {
          type: QueryTags.EmployeeWorkItems,
          id: `${arg.employeeId}-cycle-time-${arg.from ?? ''}-${arg.to ?? ''}`,
        },
      ],
      // The default range is the summary's, so the summary's average is read
      // again rather than left older than the report it links to.
      onQueryStarted: (
        { employeeId, from, to },
        { dispatch, queryFulfilled },
      ) =>
        queryFulfilled.then(
          () => {
            if (!from && !to)
              dispatch(
                employeeApi.util.invalidateTags([
                  {
                    type: QueryTags.EmployeeWorkItems,
                    id: `${employeeId}-summary`,
                  },
                ]),
              )
          },
          () => undefined,
        ),
    }),
    getEmployeeOptions: builder.query<BaseOptionType[], boolean | undefined>({
      queryFn: (includeInactive) =>
        fromApi(async () => {
          const employees = await employeesGetList({
            includeInactive: includeInactive,
          })
          const data: BaseOptionType[] = employees
            .sort((a, b) => a.displayName.localeCompare(b.displayName))
            .map((employee) => ({
              label: employee.isActive
                ? employee.displayName
                : `${employee.displayName} (Inactive)`,
              value: employee.id,
            }))
          return data
        }),
      providesTags: () => [QueryTags.EmployeeOption],
    }),
    // The employee's page, lists and Activity all change, so every employee tag goes.
    releaseEmployee: builder.mutation<
      void,
      { id: string; accessEndDate: CalendarDate }
    >({
      queryFn: ({ id, accessEndDate }) =>
        fromApi(() => employeesRelease(id, { accessEndDate })),
      invalidatesTags: unlessRefused([QueryTags.Employee]),
    }),
    activateEmployee: builder.mutation<
      void,
      { id: string; accessEndDate: CalendarDate }
    >({
      queryFn: ({ id, accessEndDate }) =>
        fromApi(() => employeesActivate(id, { accessEndDate })),
      invalidatesTags: unlessRefused([QueryTags.Employee]),
    }),
    deleteEmployee: builder.mutation<void, string>({
      queryFn: (employeeId) => fromApi(() => employeesDelete(employeeId)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.Employee, id: 'LIST' },
      ]),
    }),
    getEmployeeActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          employeesGetActivities(String(idOrKey), { page, pageSize }),
        ),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),
  }),
})

export const {
  useGetEmployeesQuery,
  useReleaseEmployeeMutation,
  useActivateEmployeeMutation,
  useGetEmployeeQuery,
  useGetEmployeeByIdQuery,
  useGetDirectReportsQuery,
  useGetEmployeeOpenWorkItemsQuery,
  useGetEmployeeWorkSummaryQuery,
  useGetEmployeeCycleTimeWorkItemsQuery,
  useGetEmployeeOptionsQuery,
  useDeleteEmployeeMutation,
  useGetEmployeeActivitiesQuery,
  useLazyGetEmployeeActivitiesQuery,
} = employeeApi
