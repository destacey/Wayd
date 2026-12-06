import { workProcessesGetList } from '@/src/services/api/work-processes'
import {
  workProcessesActivate,
  workProcessesDeactivate,
  workProcessesGet,
  workProcessesGetActivities,
  workProcessesGetSchemes,
} from '@/src/services/api/work-processes'
import {
  WorkProcessDto,
  WorkProcessListDto,
  WorkProcessSchemeDto,
  PagedResponseOfActivityLogDto,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, nullWhenNotFound, unlessRefused } from '../from-api'

// function providesList<R extends { id: string | number }[], T extends string>(
//   resultsWithIds: R | undefined,
//   tagType: T,
// ) {
//   return resultsWithIds
//     ? [
//         { type: tagType, id: 'LIST' },
//         ...resultsWithIds.map(({ id }) => ({ type: tagType, id })),
//       ]
//     : [{ type: tagType, id: 'LIST' }]
// }

export interface ChangeWorkProcessIsActiveMutationRequest {
  id: string
  isActive: boolean
}

export const workProcessApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getWorkProcesses: builder.query<WorkProcessListDto[], boolean>({
      queryFn: (includeInactive) =>
        fromApi(() => workProcessesGetList({ includeInactive })),
      // TODO: why is the id on the model optional
      //providesTags: (result, error, arg) => providesList(result, QueryTags.WorkProcess),
      providesTags: (result) => [
        QueryTags.WorkProcess,
        ...(result?.map(({ id }) => ({ type: QueryTags.WorkProcess, id })) ??
          []),
      ],
    }),
    getWorkProcess: builder.query<WorkProcessDto | null, string>({
      // A 404 reads as null so callers render their own not-found state. It
      // happens when an Azure DevOps connection still references a work
      // process that no longer exists.
      queryFn: (idOrKey: string) =>
        fromApi(() => workProcessesGet(idOrKey).catch(nullWhenNotFound)),
      // Read by key, but changed by id: both tags let a change refresh it.
      providesTags: (result, error, arg) => [
        { type: QueryTags.WorkProcess, id: arg },
        ...(result ? [{ type: QueryTags.WorkProcess, id: result.id }] : []),
      ],
    }),
    changeWorkProcessIsActive: builder.mutation<
      null,
      ChangeWorkProcessIsActiveMutationRequest
    >({
      queryFn: ({ id, isActive }) =>
        fromApi(() =>
          isActive ? workProcessesActivate(id) : workProcessesDeactivate(id),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.WorkProcess, id: arg.id },
      ]),
    }),
    getWorkProcessSchemes: builder.query<WorkProcessSchemeDto[], string>({
      queryFn: (workProcessId: string) =>
        fromApi(async () => {
          const data = await workProcessesGetSchemes(workProcessId)
          return data.sort((a, b) =>
            a.workType.name.localeCompare(b.workType.name),
          )
        }),
      providesTags: (result, error, arg) => [
        { type: QueryTags.WorkProcessScheme, id: arg },
        ...(result?.map(({ id }) => ({
          type: QueryTags.WorkProcessScheme,
          id,
        })) ?? []),
      ],
    }),

    getWorkProcessActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          workProcessesGetActivities(String(idOrKey), {
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),
  }),
  overrideExisting: false,
})

export const {
  useGetWorkProcessesQuery,
  useGetWorkProcessQuery,
  useChangeWorkProcessIsActiveMutation,
  useGetWorkProcessSchemesQuery,
  useGetWorkProcessActivitiesQuery,
  useLazyGetWorkProcessActivitiesQuery,
} = workProcessApi
