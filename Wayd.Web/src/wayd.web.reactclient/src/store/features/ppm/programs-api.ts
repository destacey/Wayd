import {
  programsActivate,
  programsCancel,
  programsComplete,
  programsCreate,
  programsDelete,
  programsGetActivities,
  programsGetProgram,
  programsGetProgramStatuses,
  programsGetPrograms,
  programsGetProjects,
  programsUpdate,
} from '@/src/services/api/programs'
import { apiSlice } from '../apiSlice'
import {
  CreateProgramRequest,
  ObjectIdAndKey,
  ProgramListDto,
  ProgramDetailsDto,
  UpdateProgramRequest,
  ProjectListDto,
  PagedResponseOfActivityLogDto,
  ProgramStatus,
  ProjectStatus,
} from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import { ppmActivityTag } from './ppm-activity-tags'
import type { BaseOptionType } from 'antd/es/select'
import { StatusOptionModel } from '@/src/components/types'

export const programsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getPrograms: builder.query<
      ProgramListDto[],
      { status?: ProgramStatus[]; portfolioId?: string } | undefined
    >({
      queryFn: (request = undefined) =>
        fromApi(() =>
          programsGetPrograms({
            status:
              (request?.status?.length ?? 0) > 0 ? request!.status : undefined,
            portfolioId: request?.portfolioId,
          }),
        ),
      providesTags: () => [{ type: QueryTags.Program, id: 'LIST' }],
    }),
    getProgram: builder.query<ProgramDetailsDto, number>({
      queryFn: (key) => fromApi(() => programsGetProgram(key.toString())),
      providesTags: (result, error, arg) => [
        { type: QueryTags.Program, id: arg },
      ],
    }),
    createProgram: builder.mutation<ObjectIdAndKey, CreateProgramRequest>({
      queryFn: (request) => fromApi(() => programsCreate(request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.Program, id: 'LIST' },
        { type: QueryTags.PortfolioPrograms, id: 'LIST' },
      ]),
    }),
    updateProgram: builder.mutation<
      void,
      { request: UpdateProgramRequest; cacheKey: number }
    >({
      queryFn: ({ request }) =>
        fromApi(() => programsUpdate(request.id, request)),
      invalidatesTags: unlessRefused((result, { request, cacheKey }) => [
        { type: QueryTags.Program, id: 'LIST' },
        { type: QueryTags.Program, id: cacheKey },
        { type: QueryTags.PortfolioPrograms, id: 'LIST' },
        ppmActivityTag(request.id),
      ]),
    }),
    activateProgram: builder.mutation<void, { id: string; cacheKey: number }>({
      queryFn: ({ id }) => fromApi(() => programsActivate(id)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.Program, id: 'LIST' },
        { type: QueryTags.Program, id: cacheKey },
        { type: QueryTags.PortfolioPrograms, id: 'LIST' },
        ppmActivityTag(id),
      ]),
    }),
    completeProgram: builder.mutation<void, { id: string; cacheKey: number }>({
      queryFn: ({ id }) => fromApi(() => programsComplete(id)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.Program, id: 'LIST' },
        { type: QueryTags.Program, id: cacheKey },
        { type: QueryTags.PortfolioPrograms, id: 'LIST' },
        ppmActivityTag(id),
      ]),
    }),
    cancelProgram: builder.mutation<void, { id: string; cacheKey: number }>({
      queryFn: ({ id }) => fromApi(() => programsCancel(id)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.Program, id: 'LIST' },
        { type: QueryTags.Program, id: cacheKey },
        { type: QueryTags.PortfolioPrograms, id: 'LIST' },
        ppmActivityTag(id),
      ]),
    }),
    deleteProgram: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => programsDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.Program, id: 'LIST' },
        { type: QueryTags.PortfolioPrograms, id: 'LIST' },
      ]),
    }),
    getProgramProjects: builder.query<
      ProjectListDto[],
      { programIdOrKey: string; status?: ProjectStatus[] }
    >({
      queryFn: ({ programIdOrKey, status }) =>
        fromApi(() =>
          programsGetProjects(programIdOrKey, {
            status: (status?.length ?? 0) > 0 ? status : undefined,
          }),
        ),
      providesTags: (result, error, { programIdOrKey }) => [
        { type: QueryTags.ProgramProjects, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: programIdOrKey },
      ],
    }),
    getProgramStatusOptions: builder.query<
      StatusOptionModel<ProgramStatus>[],
      void
    >({
      queryFn: () =>
        fromApi(async () => {
          const statuses = await programsGetProgramStatuses()

          const data: StatusOptionModel<ProgramStatus>[] = statuses
            .sort((a, b) => a.order - b.order)
            .map((s) => ({
              value: s.code,
              label: s.name,
              lifecycleCategory: s.lifecycleCategory,
            }))
          return data
        }),
      providesTags: () => [QueryTags.ProgramStatusOptions],
    }),

    getProgramOptions: builder.query<BaseOptionType[], void>({
      queryFn: () =>
        fromApi(async () => {
          const programs = await programsGetPrograms()

          const data: BaseOptionType[] = programs
            .sort((a, b) => a.name.localeCompare(b.name))
            .map((program) => ({
              label: program.name,
              value: program.id,
            }))
          return data
        }),
    }),

    getProgramActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          programsGetActivities(String(idOrKey), {
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),
  }),
})

export const {
  useGetProgramsQuery,
  useGetProgramQuery,
  useCreateProgramMutation,
  useUpdateProgramMutation,
  useActivateProgramMutation,
  useCompleteProgramMutation,
  useCancelProgramMutation,
  useDeleteProgramMutation,
  useGetProgramProjectsQuery,
  useGetProgramOptionsQuery,
  useGetProgramStatusOptionsQuery,
  useGetProgramActivitiesQuery,
  useLazyGetProgramActivitiesQuery,
} = programsApi
