import {
  PagedResponseOfActivityLogDto,
  ManageStrategicInitiativeProjectsRequest,
  ProjectListDto,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from './../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import { ppmActivityTag } from './ppm-activity-tags'
import {
  strategicInitiativesActivate,
  strategicInitiativesApprove,
  strategicInitiativesCancel,
  strategicInitiativesComplete,
  strategicInitiativesCreate,
  strategicInitiativesDelete,
  strategicInitiativesGetActivities,
  strategicInitiativesGetProjects,
  strategicInitiativesGetStrategicInitiative,
  strategicInitiativesGetStrategicInitiativeStatuses,
  strategicInitiativesGetStrategicInitiatives,
  strategicInitiativesManageProjects,
  strategicInitiativesUpdate,
} from '@/src/services/api/strategic-initiatives'
import {
  CreateStrategicInitiativeRequest,
  ObjectIdAndKey,
  StrategicInitiativeDetailsDto,
  StrategicInitiativeListDto,
  StrategicInitiativeStatus,
  UpdateStrategicInitiativeRequest,
} from '@/src/services/api/wayd.schemas'
import { StatusOptionModel } from '@/src/components/types'

export const strategicInitiativesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getStrategicInitiatives: builder.query<
      StrategicInitiativeListDto[],
      { status?: StrategicInitiativeStatus[]; portfolioId?: string } | undefined
    >({
      queryFn: (request = undefined) =>
        fromApi(() =>
          strategicInitiativesGetStrategicInitiatives({
            status:
              (request?.status?.length ?? 0) > 0 ? request!.status : undefined,
            portfolioId: request?.portfolioId,
          }),
        ),
      providesTags: () => [{ type: QueryTags.StrategicInitiative, id: 'LIST' }],
    }),
    getStrategicInitiative: builder.query<
      StrategicInitiativeDetailsDto,
      number
    >({
      queryFn: (key) =>
        fromApi(() =>
          strategicInitiativesGetStrategicInitiative(key.toString()),
        ),
      providesTags: (result, error, arg) => [
        { type: QueryTags.StrategicInitiative, id: arg },
      ],
    }),
    createStrategicInitiative: builder.mutation<
      ObjectIdAndKey,
      CreateStrategicInitiativeRequest
    >({
      queryFn: (request) => fromApi(() => strategicInitiativesCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.StrategicInitiative, id: 'LIST' },
        { type: QueryTags.PortfolioStrategicInitiatives, id: 'LIST' },
      ]),
    }),
    updateStrategicInitiative: builder.mutation<
      void,
      { request: UpdateStrategicInitiativeRequest; cacheKey: number }
    >({
      queryFn: ({ request, cacheKey }) =>
        fromApi(() => strategicInitiativesUpdate(request.id, request)),
      invalidatesTags: unlessRefused((result, { request, cacheKey }) => [
        { type: QueryTags.StrategicInitiative, id: 'LIST' },
        { type: QueryTags.StrategicInitiative, id: cacheKey },
        { type: QueryTags.PortfolioStrategicInitiatives, id: 'LIST' },
        ppmActivityTag(request.id),
      ]),
    }),
    approveStrategicInitiative: builder.mutation<
      void,
      { id: string; cacheKey: number }
    >({
      queryFn: ({ id }) => fromApi(() => strategicInitiativesApprove(id)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.StrategicInitiative, id: 'LIST' },
        { type: QueryTags.StrategicInitiative, id: cacheKey },
        { type: QueryTags.PortfolioStrategicInitiatives, id: 'LIST' },
        ppmActivityTag(id),
      ]),
    }),
    activateStrategicInitiative: builder.mutation<
      void,
      { id: string; cacheKey: number }
    >({
      queryFn: ({ id }) => fromApi(() => strategicInitiativesActivate(id)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.StrategicInitiative, id: 'LIST' },
        { type: QueryTags.StrategicInitiative, id: cacheKey },
        { type: QueryTags.PortfolioStrategicInitiatives, id: 'LIST' },
        ppmActivityTag(id),
      ]),
    }),
    completeStrategicInitiative: builder.mutation<
      void,
      { id: string; cacheKey: number }
    >({
      queryFn: ({ id }) => fromApi(() => strategicInitiativesComplete(id)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.StrategicInitiative, id: 'LIST' },
        { type: QueryTags.StrategicInitiative, id: cacheKey },
        { type: QueryTags.PortfolioStrategicInitiatives, id: 'LIST' },
        ppmActivityTag(id),
      ]),
    }),
    cancelStrategicInitiative: builder.mutation<
      void,
      { id: string; cacheKey: number }
    >({
      queryFn: ({ id }) => fromApi(() => strategicInitiativesCancel(id)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.StrategicInitiative, id: 'LIST' },
        { type: QueryTags.StrategicInitiative, id: cacheKey },
        { type: QueryTags.PortfolioStrategicInitiatives, id: 'LIST' },
        ppmActivityTag(id),
      ]),
    }),
    deleteStrategicInitiative: builder.mutation<void, { id: string }>({
      queryFn: ({ id }) => fromApi(() => strategicInitiativesDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.StrategicInitiative, id: 'LIST' },
        { type: QueryTags.PortfolioStrategicInitiatives, id: 'LIST' },
      ]),
    }),
    getStrategicInitiativeStatusOptions: builder.query<
      StatusOptionModel<StrategicInitiativeStatus>[],
      void
    >({
      queryFn: () =>
        fromApi(async () => {
          const statuses =
            await strategicInitiativesGetStrategicInitiativeStatuses()

          const data: StatusOptionModel<StrategicInitiativeStatus>[] = statuses
            .sort((a, b) => a.order - b.order)
            .map((s) => ({
              value: s.code,
              label: s.name,
              lifecycleCategory: s.lifecycleCategory,
            }))
          return data
        }),
      providesTags: () => [QueryTags.StrategicInitiativeStatusOptions],
    }),

    getStrategicInitiativeProjects: builder.query<ProjectListDto[], string>({
      queryFn: (idOrKey) =>
        fromApi(() => strategicInitiativesGetProjects(idOrKey)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.StrategicInitiativeProject, id: 'LIST' },
        { type: QueryTags.StrategicInitiativeProject, id: arg },
      ],
    }),
    manageStrategicInitiativeProjects: builder.mutation<
      void,
      ManageStrategicInitiativeProjectsRequest
    >({
      queryFn: (request) =>
        fromApi(() => strategicInitiativesManageProjects(request.id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.StrategicInitiativeProject, id: 'LIST' },
        { type: QueryTags.StrategicInitiativeProject, id: arg.id },
        ppmActivityTag(arg.id),
      ]),
    }),
    getStrategicInitiativeActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          strategicInitiativesGetActivities(String(idOrKey), {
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
  useGetStrategicInitiativesQuery,
  useGetStrategicInitiativeQuery,
  useCreateStrategicInitiativeMutation,
  useUpdateStrategicInitiativeMutation,
  useApproveStrategicInitiativeMutation,
  useActivateStrategicInitiativeMutation,
  useCompleteStrategicInitiativeMutation,
  useCancelStrategicInitiativeMutation,
  useDeleteStrategicInitiativeMutation,
  useGetStrategicInitiativeStatusOptionsQuery,
  useGetStrategicInitiativeProjectsQuery,
  useManageStrategicInitiativeProjectsMutation,
  useGetStrategicInitiativeActivitiesQuery,
  useLazyGetStrategicInitiativeActivitiesQuery,
} = strategicInitiativesApi
