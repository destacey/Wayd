import {
  workTypesGetById,
  workTypesGetList,
  workTypesUpdate,
} from '@/src/services/api/work-types'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  UpdateWorkTypeRequest,
  WorkTypeDto,
} from '@/src/services/api/wayd.schemas'

export const workTypeApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getWorkTypes: builder.query<WorkTypeDto[], boolean>({
      queryFn: (includeInactive) =>
        fromApi(() =>
          workTypesGetList({
            includeInactive: includeInactive,
          }),
        ),
      providesTags: (result) => [
        QueryTags.WorkType,
        ...(result?.map(({ id }) => ({ type: QueryTags.WorkType, id })) ?? []),
      ],
    }),
    getWorkType: builder.query<WorkTypeDto, number>({
      queryFn: (id: number) => fromApi(() => workTypesGetById(id)),
      providesTags: (result) => [{ type: QueryTags.WorkType, id: result?.id }],
    }),
    updateWorkType: builder.mutation<void, UpdateWorkTypeRequest>({
      queryFn: (request) => fromApi(() => workTypesUpdate(request.id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.WorkType, id: arg.id },
      ]),
    }),
  }),
  overrideExisting: false,
})

export const {
  useGetWorkTypesQuery,
  useGetWorkTypeQuery,
  useUpdateWorkTypeMutation,
} = workTypeApi
