import type { ThunkDispatch, UnknownAction } from '@reduxjs/toolkit'
import type { BaseOptionType } from 'antd/es/select'
import { apiSlice } from '../apiSlice'
import { type CountedList, createCountSync } from './reconcile-count'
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

/** Keeps each employee's cached open work and the summary's count of it in step. */
const openWorkCounts = createCountSync()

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
      onQueryStarted: (employeeId, { dispatch, getState, queryFulfilled }) =>
        openWorkCounts.listRequested(employeeId, queryFulfilled, () =>
          openWorkAndCount(employeeId, dispatch, getState),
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
      onQueryStarted: (employeeId, { dispatch, getState, queryFulfilled }) =>
        openWorkCounts.countRequested(employeeId, queryFulfilled, () =>
          openWorkAndCount(employeeId, dispatch, getState),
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

type ApiState = Parameters<
  ReturnType<typeof employeeApi.endpoints.getEmployeeWorkSummary.select>
>[0]

/** An employee's cached open work and the summary's count of it, and how to correct either. */
function openWorkAndCount(
  employeeId: string,
  // `any`, as RTK Query types it: naming the state would make the API's type circular.
  dispatch: ThunkDispatch<any, any, UnknownAction>,
  getState: () => unknown,
): CountedList {
  const state = getState() as ApiState
  const summary =
    employeeApi.endpoints.getEmployeeWorkSummary.select(employeeId)(state)
  return {
    list: employeeApi.endpoints.getEmployeeOpenWorkItems.select(employeeId)(
      state,
    ),
    count: {
      data: summary.data?.openWorkItemsCount,
      status: summary.status,
    },
    setCount: (count) =>
      void dispatch(
        employeeApi.util.updateQueryData(
          'getEmployeeWorkSummary',
          employeeId,
          (cached) => {
            cached.openWorkItemsCount = count
          },
        ),
      ),
    reloadList: () =>
      void dispatch(
        employeeApi.util.invalidateTags([
          { type: QueryTags.EmployeeWorkItems, id: `${employeeId}-open` },
        ]),
      ),
  }
}
