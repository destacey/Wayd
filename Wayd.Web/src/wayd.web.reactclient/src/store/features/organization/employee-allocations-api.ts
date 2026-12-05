import {
  employeesChangeAllocations,
  employeesGetAllocations,
  employeesMoveAllocation,
} from '@/src/services/api/employees'
import {
  ChangeEmployeeAllocationsRequest,
  EmployeeAllocationDto,
  MoveEmployeeAllocationRequest,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'

export type { EmployeeAllocationDto }

export const employeeAllocationsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getEmployeeAllocations: builder.query<
      EmployeeAllocationDto[],
      { employeeId: string }
    >({
      queryFn: ({ employeeId }) =>
        fromApi(() => employeesGetAllocations(employeeId)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.EmployeeAllocation, id: arg.employeeId },
      ],
    }),

    changeEmployeeAllocations: builder.mutation<
      void,
      { employeeId: string; request: ChangeEmployeeAllocationsRequest }
    >({
      queryFn: ({ employeeId, request }) =>
        fromApi(() => employeesChangeAllocations(employeeId, request)),
      // A team's capacity is made of its people's allocations, and one change
      // can touch several teams, so every team's capacity is refetched. So is
      // every sprint's burn and scope: the ideal line is weighed by who is
      // allocated.
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.EmployeeAllocation, id: arg.employeeId },
        QueryTags.TeamCapacity,
        QueryTags.SprintBurn,
        QueryTags.SprintScope,
      ]),
    }),

    moveEmployeeAllocation: builder.mutation<
      void,
      { employeeId: string; request: MoveEmployeeAllocationRequest }
    >({
      queryFn: ({ employeeId, request }) =>
        fromApi(() => employeesMoveAllocation(employeeId, request)),
      // A team's capacity is made of its people's allocations, and one change
      // can touch several teams, so every team's capacity is refetched. So is
      // every sprint's burn and scope: the ideal line is weighed by who is
      // allocated.
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.EmployeeAllocation, id: arg.employeeId },
        QueryTags.TeamCapacity,
        QueryTags.SprintBurn,
        QueryTags.SprintScope,
      ]),
    }),
  }),
})

export const {
  useGetEmployeeAllocationsQuery,
  useChangeEmployeeAllocationsMutation,
  useMoveEmployeeAllocationMutation,
} = employeeAllocationsApi
