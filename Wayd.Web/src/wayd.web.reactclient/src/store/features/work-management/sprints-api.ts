import type { ThunkDispatch, UnknownAction } from '@reduxjs/toolkit'
import { toInstant } from '@/src/utils/instant'
import {
  sprintsComplete,
  sprintsCorrectActualDates,
  sprintsGetActivities,
  sprintsGetPlanningIntervals,
  sprintsGetSprint,
  sprintsGetSprintBacklog,
  sprintsGetSprintBurn,
  sprintsGetSprintCapacity,
  sprintsGetSprintMetrics,
  sprintsGetSprintScope,
  sprintsGetSprintScopeSummary,
  sprintsGetSprintTypes,
  sprintsGetSprints,
  sprintsReopen,
  sprintsSetSprintType,
  sprintsSetTeamDaysOff,
  sprintsStart,
} from '@/src/services/api/sprints'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  NavigationDto,
  SprintBacklogItemDto,
  SprintDetailsDto,
  SprintListDto,
  SprintBurnDto,
  SprintCapacityDto,
  SprintScopeDto,
  SprintScopeSummaryDto,
  SprintTeamDayOffRequest,
  SprintWorkItemMetricsDto,
  SprintType,
  SprintTypeDto,
  PagedResponseOfActivityLogDto,
} from '@/src/services/api/wayd.schemas'

/**
 * Replaces the cached summary with the figures of a scope that has just loaded.
 * The two load at different times, and the sprint page shows both.
 */
const syncScopeSummary = (
  dispatch: ThunkDispatch<any, any, UnknownAction>,
  sprintKey: number,
  { items: _items, ...summary }: SprintScopeDto,
) =>
  dispatch(
    sprintsApi.util.upsertQueryData(
      'getSprintScopeSummary',
      sprintKey,
      summary,
    ),
  )

export const sprintsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getSprints: builder.query<SprintListDto[], void>({
      queryFn: () => fromApi(() => sprintsGetSprints()),
      providesTags: () => [{ type: QueryTags.Sprint, id: 'LIST' }],
    }),

    getSprint: builder.query<SprintDetailsDto, number>({
      queryFn: (key: number) => fromApi(() => sprintsGetSprint(key.toString())),
      providesTags: (result) => [{ type: QueryTags.Sprint, id: result?.key }],
    }),

    getSprintBacklog: builder.query<SprintBacklogItemDto[], number>({
      queryFn: (sprintKey: number) =>
        fromApi(() => sprintsGetSprintBacklog(sprintKey.toString())),
      providesTags: (result, error, sprintKey) => [
        { type: QueryTags.SprintBacklog, id: sprintKey },
      ],
    }),

    getSprintMetrics: builder.query<SprintWorkItemMetricsDto, number>({
      queryFn: (sprintKey: number) =>
        fromApi(() => sprintsGetSprintMetrics(sprintKey.toString())),
      providesTags: (result, error, sprintKey) => [
        { type: QueryTags.SprintMetrics, id: sprintKey },
      ],
    }),

    getSprintScope: builder.query<SprintScopeDto, number>({
      queryFn: (sprintKey: number) =>
        fromApi(() => sprintsGetSprintScope(sprintKey.toString())),
      providesTags: (result, error, sprintKey) => [
        { type: QueryTags.SprintScope, id: sprintKey },
      ],
      onQueryStarted: (sprintKey, { dispatch, queryFulfilled }) =>
        queryFulfilled.then(
          ({ data }) => void syncScopeSummary(dispatch, sprintKey, data),
          () => undefined,
        ),
    }),

    /** The sprint's scope figures without its work items, for views that list none. */
    getSprintScopeSummary: builder.query<SprintScopeSummaryDto, number>({
      queryFn: (sprintKey: number) =>
        fromApi(() => sprintsGetSprintScopeSummary(sprintKey.toString())),
      providesTags: (result, error, sprintKey) => [
        { type: QueryTags.SprintScope, id: sprintKey },
      ],
    }),

    getSprintBurn: builder.query<SprintBurnDto, number>({
      queryFn: (sprintKey: number) =>
        fromApi(() => sprintsGetSprintBurn(sprintKey.toString())),
      providesTags: (result, error, sprintKey) => [
        { type: QueryTags.SprintBurn, id: sprintKey },
      ],
    }),

    getSprintCapacity: builder.query<SprintCapacityDto, number>({
      queryFn: (sprintKey: number) =>
        fromApi(() => sprintsGetSprintCapacity(sprintKey.toString())),
      // Allocation and time away changes invalidate every sprint's scope tag,
      // since they change its ideal line, and so refetch this too.
      providesTags: (result, error, sprintKey) => [
        { type: QueryTags.SprintScope, id: sprintKey },
      ],
    }),

    getSprintPlanningIntervals: builder.query<NavigationDto[], number>({
      queryFn: (sprintKey: number) =>
        fromApi(() => sprintsGetPlanningIntervals(sprintKey)),
      providesTags: (result, error, sprintKey) => [
        { type: QueryTags.SprintPlanningIntervals, id: sprintKey },
      ],
    }),

    getSprintActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          sprintsGetActivities(String(idOrKey), {
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),

    startSprint: builder.mutation<
      void,
      {
        id: string
        key: number
        completeOpenSprintId?: string
        startedAt?: Date
        openSprint?: NavigationDto | null
      }
    >({
      queryFn: ({ id, completeOpenSprintId, startedAt }) =>
        fromApi(() =>
          sprintsStart(id, {
            completeOpenSprintId,
            startedAt: startedAt ? toInstant(startedAt) : undefined,
          }),
        ),
      invalidatesTags: unlessRefused((result, { id, key, openSprint }) => [
        ...sprintLifecycleTags(id, key),
        ...(openSprint
          ? sprintLifecycleTags(openSprint.id, openSprint.key)
          : []),
      ]),
    }),

    completeSprint: builder.mutation<
      void,
      { id: string; key: number; completedAt?: Date }
    >({
      queryFn: ({ id, completedAt }) =>
        fromApi(() =>
          sprintsComplete(id, {
            completedAt: completedAt ? toInstant(completedAt) : undefined,
          }),
        ),
      invalidatesTags: unlessRefused((result, { id, key }) =>
        sprintLifecycleTags(id, key),
      ),
    }),

    reopenSprint: builder.mutation<void, { id: string; key: number }>({
      queryFn: ({ id }) => fromApi(() => sprintsReopen(id)),
      invalidatesTags: unlessRefused((result, { id, key }) =>
        sprintLifecycleTags(id, key),
      ),
    }),

    correctSprintActualDates: builder.mutation<
      void,
      {
        sprints: {
          id: string
          key: number
          started?: Date
          completed?: Date
        }[]
      }
    >({
      queryFn: ({ sprints }) =>
        fromApi(() =>
          sprintsCorrectActualDates({
            sprints: sprints.map(({ id, started, completed }) => ({
              sprintId: id,
              started: started ? toInstant(started) : undefined,
              completed: completed ? toInstant(completed) : undefined,
            })),
          }),
        ),
      invalidatesTags: unlessRefused((result, { sprints }) =>
        sprints.flatMap(({ id, key }) => sprintLifecycleTags(id, key)),
      ),
    }),

    setSprintTeamDaysOff: builder.mutation<
      void,
      { id: string; key: number; teamDaysOff: SprintTeamDayOffRequest[] }
    >({
      queryFn: ({ id, teamDaysOff }) =>
        fromApi(() =>
          sprintsSetTeamDaysOff(id, {
            teamDaysOff,
          }),
        ),
      // The ideal line follows the days off, and the sprint's health is read
      // against it from the scope report as well as drawn from the burn.
      // Team days off are capacity too: the sprint's plan and every planning
      // interval's read them.
      invalidatesTags: unlessRefused((result, { id, key }) => [
        { type: QueryTags.Sprint, id: key },
        { type: QueryTags.SprintScope, id: key },
        { type: QueryTags.SprintBurn, id: key },
        { type: QueryTags.ActivityLog, id },
        QueryTags.TeamCapacity,
      ]),
    }),

    getSprintTypes: builder.query<SprintTypeDto[], void>({
      queryFn: () => fromApi(() => sprintsGetSprintTypes()),
      // The list only changes with a server release.
      keepUnusedDataFor: 60 * 60,
    }),

    setSprintType: builder.mutation<
      void,
      { id: string; key: number; sprintType?: SprintType }
    >({
      queryFn: ({ id, sprintType }) =>
        fromApi(() =>
          sprintsSetSprintType(id, {
            sprintType,
          }),
        ),
      // Every list showing the sprint shows its type.
      invalidatesTags: unlessRefused((result, { id, key }) => [
        { type: QueryTags.Sprint, id: key },
        { type: QueryTags.Sprint, id: 'LIST' },
        { type: QueryTags.ActivityLog, id },
        QueryTags.TeamSprint,
        QueryTags.ActiveSprint,
      ]),
    }),
  }),
})

// A lifecycle change moves the sprint's state, so every view of the team's
// sprints goes stale with it. The team tags are invalidated by type: they are
// keyed by team, which these mutations are not given.
function sprintLifecycleTags(id: string, key: number) {
  return [
    { type: QueryTags.Sprint, id: key },
    { type: QueryTags.Sprint, id: 'LIST' },
    { type: QueryTags.SprintMetrics, id: key },
    // The sprint's actual dates bound its scope, so every team sprint's report
    // can move with them — a start completes the previous sprint too.
    QueryTags.SprintScope,
    QueryTags.SprintBurn,
    { type: QueryTags.ActivityLog, id },
    QueryTags.TeamSprint,
    QueryTags.ActiveSprint,
    QueryTags.TeamSprintOption,
  ] as const
}

export const {
  useGetSprintsQuery,
  useGetSprintQuery,
  useGetSprintBacklogQuery,
  useGetSprintMetricsQuery,
  useGetSprintScopeQuery,
  useGetSprintScopeSummaryQuery,
  useGetSprintBurnQuery,
  useGetSprintCapacityQuery,
  useGetSprintPlanningIntervalsQuery,
  useGetSprintActivitiesQuery,
  useLazyGetSprintActivitiesQuery,
  useStartSprintMutation,
  useCompleteSprintMutation,
  useReopenSprintMutation,
  useCorrectSprintActualDatesMutation,
  useSetSprintTeamDaysOffMutation,
  useGetSprintTypesQuery,
  useSetSprintTypeMutation,
} = sprintsApi
