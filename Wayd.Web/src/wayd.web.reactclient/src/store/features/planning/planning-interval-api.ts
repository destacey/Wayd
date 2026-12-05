import {
  CreatePlanningIntervalObjectiveRequest,
  CreatePlanningIntervalRequest,
  ManagePlanningIntervalDatesRequest,
  ManagePlanningIntervalObjectiveWorkItemsRequest,
  MapPlanningIntervalSprintsRequest,
  ObjectIdAndKey,
  PagedResponseOfActivityLogDto,
  PlanningIntervalCalendarDto,
  PlanningIntervalDetailsDto,
  PlanningIntervalIterationDetailsDto,
  PlanningIntervalIterationListDto,
  PlanningIntervalIterationMetricsResponse,
  PlanningIntervalIterationSprintsDto,
  PlanningIntervalListDto,
  PlanningIntervalMetricsResponse,
  PlanningIntervalObjectiveDetailsDto,
  PlanningIntervalObjectiveHealthCheckDto,
  PlanningIntervalObjectiveListDto,
  PlanningIntervalObjectiveStatusDto,
  PlanningIntervalPredictabilityDto,
  PlanningIntervalTeamResponse,
  RiskListDto,
  SprintBacklogItemDto,
  DependencyDto,
  UpdatePlanningIntervalObjectiveRequest,
  UpdatePlanningIntervalObjectivesOrderRequest,
  UpdatePlanningIntervalRequest,
  WorkItemProgressDailyRollupDto,
  WorkItemsSummaryDto,
  PlanningIntervalCapacityDto,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import {
  planningIntervalsCreate,
  planningIntervalsCreateObjective,
  planningIntervalsDeleteObjective,
  planningIntervalsGetActivities,
  planningIntervalsGetBacklog,
  planningIntervalsGetCalendar,
  planningIntervalsGetCapacity,
  planningIntervalsGetDependencies,
  planningIntervalsGetIteration,
  planningIntervalsGetIterationBacklog,
  planningIntervalsGetIterationCategories,
  planningIntervalsGetIterationMetrics,
  planningIntervalsGetIterationSprints,
  planningIntervalsGetIterations,
  planningIntervalsGetList,
  planningIntervalsGetMetrics,
  planningIntervalsGetObjective,
  planningIntervalsGetObjectiveActivities,
  planningIntervalsGetObjectiveStatuses,
  planningIntervalsGetObjectiveWorkItemMetrics,
  planningIntervalsGetObjectiveWorkItems,
  planningIntervalsGetObjectives,
  planningIntervalsGetObjectivesHealthReport,
  planningIntervalsGetPlanningInterval,
  planningIntervalsGetPredictability,
  planningIntervalsGetRisks,
  planningIntervalsGetTeamPredictability,
  planningIntervalsGetTeams,
  planningIntervalsManageDates,
  planningIntervalsManageObjectiveWorkItems,
  planningIntervalsMapTeamSprints,
  planningIntervalsUpdate,
  planningIntervalsUpdateObjective,
  planningIntervalsUpdateObjectivesOrder,
} from '@/src/services/api/planning-intervals'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import { OptionModel } from '@/src/components/types'

// Every cached view of a sprint, whose type a mapping or an iteration's
// category decides. By type: these mutations aren't given the sprints.
const sprintTypeTags = [
  QueryTags.Sprint,
  QueryTags.TeamSprint,
  QueryTags.ActiveSprint,
] as const

export const planningIntervalApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getPlanningIntervals: builder.query<PlanningIntervalListDto[], void>({
      queryFn: () => fromApi(() => planningIntervalsGetList()),
      providesTags: () => [{ type: QueryTags.PlanningInterval, id: 'LIST' }],
    }),
    getPlanningInterval: builder.query<PlanningIntervalDetailsDto, number>({
      queryFn: (idOrKey) =>
        fromApi(() => planningIntervalsGetPlanningInterval(idOrKey.toString())),
      providesTags: (result, error, arg) => [
        { type: QueryTags.PlanningInterval, id: arg }, // typically arg is the key
      ],
    }),
    createPlanningInterval: builder.mutation<
      ObjectIdAndKey,
      CreatePlanningIntervalRequest
    >({
      queryFn: (request) => fromApi(() => planningIntervalsCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.PlanningInterval, id: 'LIST' },
      ]),
    }),
    updatePlanningInterval: builder.mutation<
      void,
      { request: UpdatePlanningIntervalRequest; cacheKey: number }
    >({
      queryFn: ({ request }) =>
        fromApi(() => planningIntervalsUpdate(request.id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PlanningInterval, id: 'LIST' },
        { type: QueryTags.PlanningInterval, id: arg.cacheKey },
        { type: QueryTags.ActivityLog, id: arg.request.id },
      ]),
    }),
    updatePlanningIntervalDates: builder.mutation<
      void,
      { request: ManagePlanningIntervalDatesRequest; cacheKey: number }
    >({
      queryFn: ({ request }) =>
        fromApi(() => planningIntervalsManageDates(request.id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PlanningInterval, id: 'LIST' },
        { type: QueryTags.PlanningInterval, id: arg.cacheKey },
        { type: QueryTags.PlanningIntervalCalendar, id: arg.cacheKey },
        { type: QueryTags.PlanningIntervalIteration, id: arg.cacheKey },
        { type: QueryTags.ActivityLog, id: arg.request.id },
        // A mapped sprint's type follows its iteration's category, and
        // removing an iteration unmaps its sprints.
        ...sprintTypeTags,
      ]),
    }),
    getPlanningIntervalCalendar: builder.query<
      PlanningIntervalCalendarDto,
      number
    >({
      queryFn: (key) =>
        fromApi(() => planningIntervalsGetCalendar(key.toString())),
      providesTags: (result, error, arg) => [
        { type: QueryTags.PlanningIntervalCalendar, id: arg }, // typically arg is the key
      ],
    }),
    getPlanningIntervalPredictability: builder.query<
      PlanningIntervalPredictabilityDto,
      number
    >({
      queryFn: (key) =>
        fromApi(() => planningIntervalsGetPredictability(key.toString())),
      providesTags: (result, error, arg) => [
        { type: QueryTags.PlanningIntervalPredictability, id: arg }, // typically arg is the key
      ],
    }),
    getPlanningIntervalCapacity: builder.query<
      PlanningIntervalCapacityDto,
      number
    >({
      queryFn: (key) =>
        fromApi(() => planningIntervalsGetCapacity(key.toString())),
      // Read from the PI's dates, iterations and teams, and from the teams'
      // allocations, time away and sprint days off, whose changes invalidate
      // the PI's tag or every team capacity tag.
      providesTags: (result, error, key) => [
        { type: QueryTags.PlanningInterval, id: key },
        { type: QueryTags.TeamCapacity, id: `planning-interval-${key}` },
      ],
    }),

    getPlanningIntervalMetrics: builder.query<
      PlanningIntervalMetricsResponse,
      number
    >({
      queryFn: (key) =>
        fromApi(() => planningIntervalsGetMetrics(key.toString())),
      providesTags: (result, error, arg) => [
        { type: QueryTags.PlanningIntervalMetrics, id: arg },
      ],
    }),
    getPlanningIntervalIterations: builder.query<
      PlanningIntervalIterationListDto[],
      number
    >({
      queryFn: (key) =>
        fromApi(() => planningIntervalsGetIterations(key.toString())),
      providesTags: (result, error, arg) => [
        { type: QueryTags.PlanningIntervalIteration, id: arg }, // typically arg is the key
      ],
    }),
    getPlanningIntervalIteration: builder.query<
      PlanningIntervalIterationDetailsDto,
      { planningIntervalKey: number; iterationKey: number }
    >({
      queryFn: ({ planningIntervalKey, iterationKey }) =>
        fromApi(() =>
          planningIntervalsGetIteration(
            planningIntervalKey.toString(),
            iterationKey.toString(),
          ),
        ),
      providesTags: (result, error, arg) => [
        {
          type: QueryTags.PlanningIntervalIteration,
          id: `${arg.planningIntervalKey}:${arg.iterationKey}`,
        },
      ],
    }),
    getIterationSprints: builder.query<
      PlanningIntervalIterationSprintsDto[],
      { idOrKey: string; iterationId?: string }
    >({
      queryFn: ({ idOrKey, iterationId }) =>
        fromApi(() =>
          planningIntervalsGetIterationSprints(idOrKey, {
            iterationId: iterationId,
          }),
        ),
      providesTags: (result, error, arg) => [
        {
          type: QueryTags.PlanningIntervalIterationSprints,
          id: arg.iterationId
            ? `${arg.idOrKey}:${arg.iterationId}`
            : arg.idOrKey,
        },
      ],
    }),
    getPlanningIntervalIterationMetrics: builder.query<
      PlanningIntervalIterationMetricsResponse,
      { planningIntervalKey: number; iterationKey: number }
    >({
      queryFn: ({ planningIntervalKey, iterationKey }) =>
        fromApi(() =>
          planningIntervalsGetIterationMetrics(
            planningIntervalKey.toString(),
            iterationKey.toString(),
          ),
        ),
      providesTags: (result, error, arg) => [
        {
          type: QueryTags.PlanningIntervalIterationMetrics,
          id: `${arg.planningIntervalKey}:${arg.iterationKey}`,
        },
      ],
    }),
    getPlanningIntervalBacklog: builder.query<SprintBacklogItemDto[], number>({
      queryFn: (planningIntervalKey) =>
        fromApi(() =>
          planningIntervalsGetBacklog(planningIntervalKey.toString()),
        ),
      providesTags: (result, error, arg) => [
        { type: QueryTags.PlanningIntervalBacklog, id: arg },
      ],
    }),
    getPlanningIntervalDependencies: builder.query<DependencyDto[], number>({
      queryFn: (planningIntervalKey) =>
        fromApi(() =>
          planningIntervalsGetDependencies(planningIntervalKey.toString()),
        ),
      providesTags: (result, error, arg) => [
        QueryTags.PlanningIntervalDependencies,
        { type: QueryTags.PlanningIntervalDependencies, id: arg },
      ],
    }),
    getPlanningIntervalIterationBacklog: builder.query<
      SprintBacklogItemDto[],
      { planningIntervalKey: number; iterationKey: number }
    >({
      queryFn: ({ planningIntervalKey, iterationKey }) =>
        fromApi(() =>
          planningIntervalsGetIterationBacklog(
            planningIntervalKey.toString(),
            iterationKey.toString(),
          ),
        ),
      providesTags: (result, error, arg) => [
        {
          type: QueryTags.PlanningIntervalIterationBacklog,
          id: `${arg.planningIntervalKey}:${arg.iterationKey}`,
        },
      ],
    }),
    getPlanningIntervalIterationCategoryOptions: builder.query<
      OptionModel<number>[],
      void
    >({
      queryFn: () =>
        fromApi(async () => {
          const categories = await planningIntervalsGetIterationCategories()

          const data: OptionModel<number>[] = categories
            .sort((a, b) => a.order - b.order)
            .map((t) => ({
              label: t.name,
              value: t.id,
            }))

          return data
        }),

      providesTags: () => [
        { type: QueryTags.PlanningIntervalIterationTypeOptions, id: 'LIST' },
      ],
    }),
    getPlanningIntervalTeams: builder.query<
      PlanningIntervalTeamResponse[],
      number
    >({
      queryFn: (key) =>
        fromApi(() => planningIntervalsGetTeams(key.toString())),
      providesTags: (result, error, arg) => [
        { type: QueryTags.PlanningIntervalTeam, id: arg }, // typically arg is the key
      ],
    }),
    getPlanningIntervalTeamPredictability: builder.query<
      number | null,
      { planningIntervalKey: number; teamId: string }
    >({
      queryFn: ({ planningIntervalKey, teamId }) =>
        fromApi(() =>
          planningIntervalsGetTeamPredictability(
            planningIntervalKey.toString(),
            teamId,
          ),
        ),
      providesTags: (result, error, arg) => [
        {
          type: QueryTags.PlanningIntervalTeamPredictability,
          id: `${arg.planningIntervalKey}:${arg.teamId}`,
        },
      ],
    }),
    mapTeamSprints: builder.mutation<
      void,
      {
        planningIntervalId: string
        teamId: string
        request: MapPlanningIntervalSprintsRequest
        cacheKey: number
      }
    >({
      queryFn: ({ planningIntervalId, teamId, request }) =>
        fromApi(() =>
          planningIntervalsMapTeamSprints(planningIntervalId, teamId, request),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PlanningInterval, id: arg.cacheKey },
        { type: QueryTags.PlanningIntervalIteration, id: arg.cacheKey },
        { type: QueryTags.PlanningIntervalTeam, id: arg.cacheKey },
        { type: QueryTags.PlanningIntervalIterationSprints, id: arg.cacheKey },
        { type: QueryTags.ActivityLog, id: arg.planningIntervalId },
        // A mapped sprint's type follows its iteration's category.
        ...sprintTypeTags,
      ]),
    }),
    getPlanningIntervalObjectives: builder.query<
      PlanningIntervalObjectiveListDto[],
      {
        planningIntervalKey: number
        teamId?: string
      }
    >({
      queryFn: (request) =>
        fromApi(() =>
          planningIntervalsGetObjectives(
            request.planningIntervalKey.toString(),
            { teamId: request.teamId },
          ),
        ),
      providesTags: (result) => [
        { type: QueryTags.PlanningIntervalObjective, id: 'LIST' },
        ...(result ?? []).map(({ key }) => ({
          type: QueryTags.PlanningIntervalObjective,
          id: key,
        })),
      ],
    }),
    getPlanningIntervalObjective: builder.query<
      PlanningIntervalObjectiveDetailsDto,
      { planningIntervalKey: string; objectiveKey: string }
    >({
      queryFn: (request) =>
        fromApi(() =>
          planningIntervalsGetObjective(
            request.planningIntervalKey,
            request.objectiveKey,
          ),
        ),
      providesTags: (result, error, arg) => [
        { type: QueryTags.PlanningIntervalObjective, id: arg.objectiveKey },
      ],
    }),
    createPlanningIntervalObjective: builder.mutation<
      ObjectIdAndKey,
      {
        request: CreatePlanningIntervalObjectiveRequest
        planningIntervalKey: number
      }
    >({
      queryFn: ({ request }) =>
        fromApi(() =>
          planningIntervalsCreateObjective(request.planningIntervalId, request),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PlanningIntervalObjective, id: 'LIST' },
        {
          type: QueryTags.PlanningIntervalPredictability,
          id: arg.planningIntervalKey,
        },
        {
          type: QueryTags.PlanningIntervalTeamPredictability,
          id: `${arg.planningIntervalKey}:${arg.request.teamId}`,
        },
        ...(result ? [{ type: QueryTags.ActivityLog, id: result.id }] : []),
      ]),
    }),
    updatePlanningIntervalObjective: builder.mutation<
      void,
      {
        request: UpdatePlanningIntervalObjectiveRequest
        objectiveKey: number
        planningIntervalKey: number
        teamId: string
      }
    >({
      queryFn: ({ request }) =>
        fromApi(() =>
          planningIntervalsUpdateObjective(
            request.planningIntervalId,
            request.objectiveId,
            request,
          ),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PlanningIntervalObjective, id: 'LIST' },
        { type: QueryTags.PlanningIntervalObjective, id: arg.objectiveKey },
        {
          type: QueryTags.PlanningIntervalPredictability,
          id: arg.planningIntervalKey,
        },
        {
          type: QueryTags.PlanningIntervalTeamPredictability,
          id: `${arg.planningIntervalKey}:${arg.teamId}`,
        },
        { type: QueryTags.ActivityLog, id: arg.request.objectiveId },
      ]),
    }),
    updateObjectivesOrder: builder.mutation<
      void,
      UpdatePlanningIntervalObjectivesOrderRequest
    >({
      queryFn: (request) =>
        fromApi(() =>
          planningIntervalsUpdateObjectivesOrder(
            request.planningIntervalId,
            request,
          ),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PlanningIntervalObjective },
        ...Object.keys(arg.objectives).map((objectiveId) => ({
          type: QueryTags.ActivityLog,
          id: objectiveId,
        })),
      ]),
    }),
    deletePlanningIntervalObjective: builder.mutation<
      void,
      {
        planningIntervalId: string
        planningIntervalKey: number
        objectiveId: string
        objectiveKey: number
        teamId: string
      }
    >({
      queryFn: ({ planningIntervalId, objectiveId }) =>
        fromApi(() =>
          planningIntervalsDeleteObjective(planningIntervalId, objectiveId),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PlanningIntervalObjective, id: 'LIST' },
        { type: QueryTags.PlanningIntervalObjective, id: arg.objectiveKey },
        {
          type: QueryTags.PlanningIntervalPredictability,
          id: arg.planningIntervalKey,
        },
        {
          type: QueryTags.PlanningIntervalTeamPredictability,
          id: `${arg.planningIntervalKey}:${arg.teamId}`,
        },
        { type: QueryTags.ActivityLog, id: arg.objectiveId },
      ]),
    }),
    getObjectiveWorkItems: builder.query<
      WorkItemsSummaryDto,
      {
        planningIntervalKey: string
        objectiveKey: string
      }
    >({
      queryFn: (request) =>
        fromApi(() =>
          planningIntervalsGetObjectiveWorkItems(
            request.planningIntervalKey,
            request.objectiveKey,
          ),
        ),
      providesTags: (result, error, arg) => [
        {
          type: QueryTags.PlanningIntervalObjectiveWorkItemsSummary,
          id: arg.objectiveKey,
        },
      ],
    }),
    getObjectiveWorkItemMetrics: builder.query<
      WorkItemProgressDailyRollupDto[],
      {
        planningIntervalKey: string
        objectiveKey: string
      }
    >({
      queryFn: (request) =>
        fromApi(() =>
          planningIntervalsGetObjectiveWorkItemMetrics(
            request.planningIntervalKey,
            request.objectiveKey,
          ),
        ),
      providesTags: (result, error, arg) => [
        {
          type: QueryTags.PlanningIntervalObjectiveWorkItemMetric,
          id: arg.objectiveKey,
        },
      ],
    }),
    manageObjectiveWorkItems: builder.mutation<
      void,
      {
        request: ManagePlanningIntervalObjectiveWorkItemsRequest
        cacheKey: string
      }
    >({
      queryFn: ({ request }) =>
        fromApi(() =>
          planningIntervalsManageObjectiveWorkItems(
            request.planningIntervalId,
            request.objectiveId,
            request,
          ),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        {
          type: QueryTags.PlanningIntervalObjectiveWorkItemsSummary,
          id: arg.cacheKey,
        },
      ]),
    }),
    getPlanningIntervalObjectivesHealthReport: builder.query<
      PlanningIntervalObjectiveHealthCheckDto[],
      { planningIntervalKey: number; teamId?: string }
    >({
      queryFn: (request) =>
        fromApi(() =>
          planningIntervalsGetObjectivesHealthReport(
            request.planningIntervalKey.toString(),
            { teamId: request.teamId },
          ),
        ),
    }),
    getPlanningIntervalObjectiveStatuses: builder.query<
      PlanningIntervalObjectiveStatusDto[],
      void
    >({
      queryFn: () => fromApi(() => planningIntervalsGetObjectiveStatuses()),
      providesTags: (result, error, arg) => [
        {
          type: QueryTags.PlanningIntervalObjectiveStatus,
          id: 'LIST',
        },
      ],
    }),
    getPlanningIntervalObjectiveStatusOptions: builder.query<
      OptionModel<number>[],
      void
    >({
      queryFn: () =>
        fromApi(async () => {
          const types = await planningIntervalsGetObjectiveStatuses()

          const data: OptionModel<number>[] = types
            .sort((a, b) => a.order - b.order)
            .map((t) => ({
              label: t.name,
              value: t.id,
            }))

          return data
        }),

      providesTags: () => [
        { type: QueryTags.PlanningIntervalObjectiveStatusOptions, id: 'LIST' },
      ],
    }),
    getPlanningIntervalRisks: builder.query<
      RiskListDto[],
      {
        planningIntervalKey: number
        includeClosed?: boolean
        teamId?: string
      }
    >({
      queryFn: (request) =>
        fromApi(() =>
          planningIntervalsGetRisks(request.planningIntervalKey.toString(), {
            includeClosed: request.includeClosed,
            teamId: request.teamId,
          }),
        ),
      providesTags: (result, error, arg) => [
        {
          type: QueryTags.PlanningIntervalRisk,
          id: arg.teamId
            ? `${arg.planningIntervalKey}:${arg.teamId}`
            : arg.planningIntervalKey,
        },
      ],
    }),
    getPlanningIntervalActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          planningIntervalsGetActivities(String(idOrKey), {
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),
    getPlanningIntervalObjectiveActivities: builder.query<
      PagedResponseOfActivityLogDto,
      {
        planningIntervalIdOrKey: string | number
        objectiveIdOrKey: string | number
        page?: number
        pageSize?: number
      }
    >({
      queryFn: ({
        planningIntervalIdOrKey,
        objectiveIdOrKey,
        page,
        pageSize,
      }) =>
        fromApi(() =>
          planningIntervalsGetObjectiveActivities(
            String(planningIntervalIdOrKey),
            String(objectiveIdOrKey),
            { page: page, pageSize: pageSize },
          ),
        ),
      providesTags: (result, error, { objectiveIdOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(objectiveIdOrKey) },
      ],
    }),
  }),
})

export const {
  useGetPlanningIntervalsQuery,
  useGetPlanningIntervalQuery,
  useCreatePlanningIntervalMutation,
  useUpdatePlanningIntervalMutation,
  useUpdatePlanningIntervalDatesMutation,
  useGetPlanningIntervalCalendarQuery,
  useGetPlanningIntervalPredictabilityQuery,
  useGetPlanningIntervalMetricsQuery,
  useGetPlanningIntervalCapacityQuery,
  useGetPlanningIntervalIterationsQuery,
  useGetPlanningIntervalIterationQuery,
  useGetPlanningIntervalIterationMetricsQuery,
  useGetPlanningIntervalBacklogQuery,
  useGetPlanningIntervalDependenciesQuery,
  useGetPlanningIntervalIterationBacklogQuery,
  useGetIterationSprintsQuery,
  useGetPlanningIntervalIterationCategoryOptionsQuery,
  useGetPlanningIntervalTeamsQuery,
  useGetPlanningIntervalTeamPredictabilityQuery,
  useMapTeamSprintsMutation,
  useGetPlanningIntervalObjectivesQuery,
  useGetPlanningIntervalObjectiveQuery,
  useCreatePlanningIntervalObjectiveMutation,
  useUpdatePlanningIntervalObjectiveMutation,
  useUpdateObjectivesOrderMutation,
  useDeletePlanningIntervalObjectiveMutation,
  useGetObjectiveWorkItemsQuery,
  useGetObjectiveWorkItemMetricsQuery,
  useManageObjectiveWorkItemsMutation,
  useGetPlanningIntervalObjectivesHealthReportQuery,
  useGetPlanningIntervalObjectiveStatusesQuery,
  useGetPlanningIntervalObjectiveStatusOptionsQuery,
  useGetPlanningIntervalRisksQuery,
  useGetPlanningIntervalActivitiesQuery,
  useLazyGetPlanningIntervalActivitiesQuery,
  useGetPlanningIntervalObjectiveActivitiesQuery,
  useLazyGetPlanningIntervalObjectiveActivitiesQuery,
} = planningIntervalApi
