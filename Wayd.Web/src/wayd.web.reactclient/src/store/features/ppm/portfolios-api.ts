import {
  portfoliosActivate,
  portfoliosArchive,
  portfoliosAssignScoringModel,
  portfoliosClearScoringModel,
  portfoliosClose,
  portfoliosCreate,
  portfoliosDelete,
  portfoliosGetActivities,
  portfoliosGetPortfolio,
  portfoliosGetPortfolioOptions,
  portfoliosGetPortfolioStatuses,
  portfoliosGetPortfolios,
  portfoliosGetPrograms,
  portfoliosGetProjects,
  portfoliosGetRankingScoreboard,
  portfoliosGetStrategicInitiatives,
  portfoliosMoveProjectRanks,
  portfoliosRebalanceProjectRanks,
  portfoliosUpdate,
} from '@/src/services/api/portfolios'
import { apiSlice } from '../apiSlice'
import {
  CreatePortfolioRequest,
  MoveProjectRanksRequest,
  ObjectIdAndKey,
  PortfolioRankingScoreboardDto,
  ProgramListDto,
  ProjectListDto,
  ProjectPortfolioDetailsDto,
  ProjectPortfolioListDto,
  StrategicInitiativeListDto,
  UpdatePortfolioRequest,
  PagedResponseOfActivityLogDto,
  ProgramStatus,
  ProjectPortfolioStatus,
  ProjectStatus,
  StrategicInitiativeStatus,
} from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import { ppmActivityTag } from './ppm-activity-tags'
import type { BaseOptionType } from 'antd/es/select'
import { OptionModel } from '@/src/components/types'

export const portfoliosApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getPortfolios: builder.query<
      ProjectPortfolioListDto[],
      ProjectPortfolioStatus[] | undefined
    >({
      queryFn: (portfolioState = undefined) =>
        fromApi(() => portfoliosGetPortfolios({ status: portfolioState })),
      providesTags: () => [{ type: QueryTags.Portfolio, id: 'LIST' }],
    }),
    getPortfolio: builder.query<ProjectPortfolioDetailsDto, number>({
      queryFn: (key) => fromApi(() => portfoliosGetPortfolio(key.toString())),
      providesTags: (result, error, arg) => [
        { type: QueryTags.Portfolio, id: arg },
      ],
    }),
    createPortfolio: builder.mutation<ObjectIdAndKey, CreatePortfolioRequest>({
      queryFn: (request) => fromApi(() => portfoliosCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.Portfolio, id: 'LIST' },
      ]),
    }),
    updatePortfolio: builder.mutation<
      void,
      { request: UpdatePortfolioRequest; cacheKey: number }
    >({
      queryFn: ({ request, cacheKey }) =>
        fromApi(() => portfoliosUpdate(request.id, request)),
      invalidatesTags: unlessRefused((result, { request, cacheKey }) => [
        { type: QueryTags.Portfolio, id: 'LIST' },
        { type: QueryTags.Portfolio, id: cacheKey },
        ppmActivityTag(request.id),
      ]),
    }),
    activatePortfolio: builder.mutation<void, { id: string; cacheKey: number }>(
      {
        queryFn: ({ id }) => fromApi(() => portfoliosActivate(id)),
        invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
          { type: QueryTags.Portfolio, id: 'LIST' },
          { type: QueryTags.Portfolio, id: cacheKey },
          ppmActivityTag(id),
        ]),
      },
    ),
    closePortfolio: builder.mutation<void, { id: string; cacheKey: number }>({
      queryFn: ({ id }) => fromApi(() => portfoliosClose(id)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.Portfolio, id: 'LIST' },
        { type: QueryTags.Portfolio, id: cacheKey },
        ppmActivityTag(id),
      ]),
    }),
    archivePortfolio: builder.mutation<void, { id: string; cacheKey: number }>({
      queryFn: ({ id }) => fromApi(() => portfoliosArchive(id)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.Portfolio, id: 'LIST' },
        { type: QueryTags.Portfolio, id: cacheKey },
        ppmActivityTag(id),
      ]),
    }),
    deletePortfolio: builder.mutation<
      void,
      { portfolioId: string; cacheKey: number }
    >({
      queryFn: ({ portfolioId }) =>
        fromApi(() => portfoliosDelete(portfolioId)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.Portfolio, id: 'LIST' },
      ]),
    }),
    assignPortfolioScoringModel: builder.mutation<
      void,
      { id: string; scoringModelId: string; cacheKey: number }
    >({
      queryFn: ({ id, scoringModelId }) =>
        fromApi(() =>
          portfoliosAssignScoringModel(id, {
            scoringModelId,
          }),
        ),
      invalidatesTags: unlessRefused((result, { cacheKey, id }) => [
        { type: QueryTags.Portfolio, id: cacheKey },
        ppmActivityTag(id),
        { type: QueryTags.PortfolioRankingScoreboard, id: 'LIST' },
        { type: QueryTags.PortfolioRankingScoreboard, id },
      ]),
    }),
    clearPortfolioScoringModel: builder.mutation<
      void,
      { id: string; cacheKey: number }
    >({
      queryFn: ({ id }) => fromApi(() => portfoliosClearScoringModel(id)),
      invalidatesTags: unlessRefused((result, { cacheKey, id }) => [
        { type: QueryTags.Portfolio, id: cacheKey },
        ppmActivityTag(id),
        { type: QueryTags.PortfolioRankingScoreboard, id: 'LIST' },
        { type: QueryTags.PortfolioRankingScoreboard, id },
      ]),
    }),
    movePortfolioProjectRanks: builder.mutation<
      void,
      { id: string; request: MoveProjectRanksRequest; portfolioIdOrKey: string }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => portfoliosMoveProjectRanks(id, request)),
      invalidatesTags: unlessRefused((result, { portfolioIdOrKey }) => [
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.PortfolioProjects, id: portfolioIdOrKey },
      ]),
    }),
    rebalancePortfolioProjectRanks: builder.mutation<
      void,
      { id: string; portfolioIdOrKey: string }
    >({
      queryFn: ({ id }) => fromApi(() => portfoliosRebalanceProjectRanks(id)),
      invalidatesTags: unlessRefused((result, { portfolioIdOrKey }) => [
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.PortfolioProjects, id: portfolioIdOrKey },
      ]),
    }),
    getPortfolioRankingScoreboard: builder.query<
      PortfolioRankingScoreboardDto,
      string
    >({
      queryFn: (portfolioId) =>
        fromApi(() => portfoliosGetRankingScoreboard(portfolioId)),
      providesTags: (result, error, portfolioId) => [
        { type: QueryTags.PortfolioRankingScoreboard, id: 'LIST' },
        { type: QueryTags.PortfolioRankingScoreboard, id: portfolioId },
      ],
    }),
    getPortfolioPrograms: builder.query<
      ProgramListDto[],
      { portfolioIdOrKey: string; status?: ProgramStatus[] }
    >({
      queryFn: ({ portfolioIdOrKey, status }) =>
        fromApi(() =>
          portfoliosGetPrograms(portfolioIdOrKey, {
            status: (status?.length ?? 0) > 0 ? status : undefined,
          }),
        ),
      providesTags: (result, error, { portfolioIdOrKey }) => [
        { type: QueryTags.PortfolioPrograms, id: 'LIST' },
        { type: QueryTags.PortfolioPrograms, id: portfolioIdOrKey },
      ],
    }),
    getPortfolioProjects: builder.query<
      ProjectListDto[],
      { portfolioIdOrKey: string; status?: ProjectStatus[] }
    >({
      queryFn: ({ portfolioIdOrKey, status }) =>
        fromApi(() =>
          portfoliosGetProjects(portfolioIdOrKey, {
            status: status,
          }),
        ),
      providesTags: (result, error, { portfolioIdOrKey }) => [
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.PortfolioProjects, id: portfolioIdOrKey },
      ],
    }),
    getPortfolioStrategicInitiatives: builder.query<
      StrategicInitiativeListDto[],
      { portfolioIdOrKey: string; status?: StrategicInitiativeStatus[] }
    >({
      queryFn: ({ portfolioIdOrKey, status }) =>
        fromApi(() =>
          portfoliosGetStrategicInitiatives(portfolioIdOrKey, {
            status: (status?.length ?? 0) > 0 ? status : undefined,
          }),
        ),
      providesTags: (result, error, { portfolioIdOrKey }) => [
        { type: QueryTags.PortfolioStrategicInitiatives, id: 'LIST' },
        { type: QueryTags.PortfolioStrategicInitiatives, id: portfolioIdOrKey },
      ],
    }),
    getPortfolioStatusOptions: builder.query<
      OptionModel<ProjectPortfolioStatus>[],
      void
    >({
      queryFn: () =>
        fromApi(async () => {
          const statuses = await portfoliosGetPortfolioStatuses()

          const data: OptionModel<ProjectPortfolioStatus>[] = statuses
            .sort((a, b) => a.order - b.order)
            .map((s) => ({
              value: s.code,
              label: s.name,
            }))
          return data
        }),
      providesTags: () => [QueryTags.PortfolioStatusOptions],
    }),

    getPortfolioOptions: builder.query<BaseOptionType[], void>({
      queryFn: () =>
        fromApi(async () => {
          const portfolios = await portfoliosGetPortfolioOptions()

          const data: BaseOptionType[] = portfolios
            .sort((a, b) => a.name.localeCompare(b.name))
            .map((category) => ({
              label: category.name,
              value: category.id,
            }))
          return data
        }),
    }),
    getPortfolioProgramOptions: builder.query<BaseOptionType[], string>({
      queryFn: (portfolioIdOrKey) =>
        fromApi(async () => {
          // TODO: hard coding status for now.  Need status values from the client.
          const programs = await portfoliosGetPrograms(portfolioIdOrKey, {
            status: [ProgramStatus.Active],
          })

          const data: BaseOptionType[] = programs
            .sort((a, b) => a.name.localeCompare(b.name))
            .map((category) => ({
              label: category.name,
              value: category.id,
            }))
          return data
        }),
      providesTags: (result, error, arg) => [
        { type: QueryTags.PortfolioPrograms, id: 'LIST' },
        { type: QueryTags.PortfolioPrograms, id: arg },
      ],
    }),

    getPortfolioActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          portfoliosGetActivities(String(idOrKey), {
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
  useGetPortfoliosQuery,
  useGetPortfolioQuery,
  useCreatePortfolioMutation,
  useUpdatePortfolioMutation,
  useActivatePortfolioMutation,
  useClosePortfolioMutation,
  useArchivePortfolioMutation,
  useDeletePortfolioMutation,
  useAssignPortfolioScoringModelMutation,
  useClearPortfolioScoringModelMutation,
  useMovePortfolioProjectRanksMutation,
  useRebalancePortfolioProjectRanksMutation,
  useGetPortfolioRankingScoreboardQuery,
  useGetPortfolioProgramsQuery,
  useGetPortfolioProjectsQuery,
  useGetPortfolioStrategicInitiativesQuery,
  useGetPortfolioOptionsQuery,
  useGetPortfolioProgramOptionsQuery,
  useGetPortfolioStatusOptionsQuery,
  useGetPortfolioActivitiesQuery,
  useLazyGetPortfolioActivitiesQuery,
} = portfoliosApi
