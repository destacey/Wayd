import type { ThunkDispatch, UnknownAction } from '@reduxjs/toolkit'
import { type Instant, toInstant } from '@/src/utils/instant'
import {
  DeactivateTeamOfTeamsRequest,
  DeactivateTeamRequest,
  FunctionalOrganizationChartDto,
  AddTeamMembershipRequest,
  UpdateTeamMembershipRequest,
  TeamMembershipDto,
  RiskListDto,
  SprintListDto,
  SprintDetailsDto,
  TeamSprintMetricsDto,
  TeamCadenceMetricsDto,
  TeamDetailsDto,
  TeamOfTeamsDetailsDto,
  CycleTimeWorkItemsDto,
  SetTeamOperatingModelRequest,
  UpdateTeamOperatingModelRequest,
  TeamOperatingModelDetailsDto,
  PagedResponseOfActivityLogDto,
  OperatingModelDefaultsDto,
  SetTeamOfTeamsOperatingModelRequest,
  UpdateTeamOfTeamsOperatingModelRequest,
  TeamOfTeamsOperatingModelDetailsDto,
  ObjectIdAndKey,
} from '@/src/services/api/wayd.schemas'
import {
  CreateTeamFormValues,
  EditTeamFormValues,
  TeamListItem,
  TeamTypeName,
} from '@/src/app/organizations/types'
import { apiSlice } from '../apiSlice'
import { type CountedList, createCountSync } from './reconcile-count'
import { QueryTags } from '../query-tags'
import { fromApi, nullWhenNotFound, unlessRefused } from '../from-api'
import { ownerDependentTags } from './record-owners-api'
import {
  teamsAddTeamMembership,
  teamsCreate,
  teamsDeactivate,
  teamsDeleteOperatingModel,
  teamsGetActiveSprint,
  teamsGetActivities,
  teamsGetById,
  teamsGetCadenceMetrics,
  teamsGetDependencyAnalysis,
  teamsGetFunctionalOrganizationChart,
  teamsGetList,
  teamsGetOperatingModel,
  teamsGetOperatingModelAsOf,
  teamsGetOperatingModelDefaults,
  teamsGetOperatingModels,
  teamsGetOperatingModelsForTeams,
  teamsGetRisks,
  teamsGetSprintMetrics,
  teamsGetSprints,
  teamsGetTeamBacklog,
  teamsGetTeamBacklogCount,
  teamsGetTeamBacklogHealth,
  teamsGetTeamDependencies,
  teamsGetTeamMemberships,
  teamsGetTeamWorkDistribution,
  teamsGetTeamCycleTimeWorkItems,
  teamsHasEverBeenScrum,
  teamsRemoveTeamMembership,
  teamsSetOperatingModel,
  teamsUpdate,
  teamsUpdateOperatingModel,
  teamsUpdateTeamMembership,
} from '@/src/services/api/teams'
import {
  teamsOfTeamsAddTeamMembership,
  teamsOfTeamsCreate,
  teamsOfTeamsDeactivate,
  teamsOfTeamsDeleteOperatingModel,
  teamsOfTeamsGetActivities,
  teamsOfTeamsGetById,
  teamsOfTeamsGetDependencies,
  teamsOfTeamsGetDependencyAnalysis,
  teamsOfTeamsGetList,
  teamsOfTeamsGetOperatingModel,
  teamsOfTeamsGetOperatingModelDefaults,
  teamsOfTeamsGetOperatingModels,
  teamsOfTeamsGetRisks,
  teamsOfTeamsGetTeamMemberships,
  teamsOfTeamsGetWorkDistribution,
  teamsOfTeamsRemoveTeamMembership,
  teamsOfTeamsSetOperatingModel,
  teamsOfTeamsUpdate,
  teamsOfTeamsUpdateOperatingModel,
  teamsOfTeamsUpdateTeamMembership,
} from '@/src/services/api/teams-of-teams'
import type { BaseOptionType } from 'antd/es/select'
import {
  BacklogHealthThresholds,
  DependencyDto,
  TeamRelationships,
  WorkDistributionDimension,
  WorkDistributionMeasure,
  TeamWorkDistributionDto,
  TeamBacklogHealthDto,
  TeamDependencyAnalysisDto,
  ThemeCounting,
  UnestimatedHandling,
  WorkItemBacklogItemDto,
} from '@/src/services/api/wayd.schemas'
import { OptionModel } from '@/src/components/types'
import { CalendarDate, toCalendarDate } from '@/src/utils'

export interface GetTeamBacklogHealthRequest {
  teamIdOrCode: string
  lookbackDays?: number
  /** Omitted thresholds take the API's defaults. */
  thresholds?: Partial<BacklogHealthThresholds>
}

export interface GetTeamWorkDistributionRequest {
  /** Teams of teams are served by their own endpoint, which rolls up every team beneath them. */
  teamType: 'team' | 'team-of-teams'
  teamIdOrCode: string
  /** yyyy-MM-dd, inclusive. */
  from: string
  /** yyyy-MM-dd, inclusive. */
  to: string
  dimension: WorkDistributionDimension
  measure: WorkDistributionMeasure
  unestimated: UnestimatedHandling
  themeCounting: ThemeCounting
  teamRelationships: TeamRelationships
}

export interface GetTeamDependencyAnalysisRequest {
  /** Teams of teams are served by their own endpoint, which covers every team beneath them. */
  teamType: 'team' | 'team-of-teams'
  teamIdOrCode: string
  /** yyyy-MM-dd, inclusive. */
  from: string
  /** yyyy-MM-dd, inclusive. */
  to: string
}

/**
 * The operating-model `asOfDate` parameters are bound as a `DateTime` and read
 * as its UTC date, and the client sends `toISOString()`. UTC midnight of the
 * day is the only instant that names the same day in every viewer's zone.
 */
const asOfDateParam = (asOfDate?: CalendarDate): Instant | undefined =>
  asOfDate ? toInstant(new Date(`${asOfDate}T00:00:00Z`)) : undefined

/**
 * What a team's operating model changes besides itself: the team's details
 * show its sizing method, and the server measures sprint and iteration
 * metrics, backlog health and work distribution in it. Invalidated by type, since a
 * sprint, iteration or team of teams is cached under its own key, not the
 * team's.
 */
const operatingModelDependentTags = [
  QueryTags.Team,
  QueryTags.TeamBacklog,
  QueryTags.SprintMetrics,
  QueryTags.PlanningIntervalIterationMetrics,
] as const

/**
 * What a team's place in the hierarchy changes besides the memberships: the
 * parent and the business organization shown for it and for every team beneath.
 */
const hierarchyDependentTags = ownerDependentTags

/** Keeps each team's cached backlog and backlog count in step. */
const backlogCounts = createCountSync()

export const teamApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getTeams: builder.query<TeamListItem[], boolean>({
      queryFn: (includeInactive) =>
        fromApi(async () => {
          const [teams, teamsOfTeams] = await Promise.all([
            teamsGetList({ includeInactive: includeInactive }),
            teamsOfTeamsGetList({ includeInactive: includeInactive }),
          ])
          return [
            ...(teams as TeamListItem[]),
            ...(teamsOfTeams as TeamListItem[]),
          ]
        }),
      providesTags: (result, error, includeInactive) => {
        const tags = [
          { type: QueryTags.Team, id: `LIST-${includeInactive}` },
          QueryTags.Team,
        ]
        if (result) {
          result.forEach((team) => {
            tags.push({ type: QueryTags.Team, id: team.id })
          })
        }
        return tags
      },
    }),

    deactivateTeam: builder.mutation<null, DeactivateTeamRequest>({
      queryFn: (request) =>
        fromApi(async () => {
          await teamsDeactivate(request.id, request)
        }),
      invalidatesTags: unlessRefused((result, request) => [
        // A business organization's page lists only active teams.
        QueryTags.RecordOwner,
        // Each list and options query, with and without inactive teams.
        { type: QueryTags.Team, id: 'LIST-true' },
        { type: QueryTags.Team, id: 'LIST-false' },
        { type: QueryTags.TeamOptions, id: 'OPTIONS-true' },
        { type: QueryTags.TeamOptions, id: 'OPTIONS-false' },
        { type: QueryTags.TeamOptions, id: 'TEAM_OF_TEAMS-true' },
        { type: QueryTags.TeamOptions, id: 'TEAM_OF_TEAMS-false' },
        { type: QueryTags.ActivityLog, id: request.id },
      ]),
    }),

    deactivateTeamOfTeams: builder.mutation<null, DeactivateTeamOfTeamsRequest>(
      {
        queryFn: (request) =>
          fromApi(async () => {
            await teamsOfTeamsDeactivate(request.id, request)
          }),
        invalidatesTags: unlessRefused((result, request) => [
          // A business organization's page lists only active teams.
          QueryTags.RecordOwner,
          // Each list and options query, with and without inactive teams.
          { type: QueryTags.Team, id: 'LIST-true' },
          { type: QueryTags.Team, id: 'LIST-false' },
          { type: QueryTags.TeamOptions, id: 'OPTIONS-true' },
          { type: QueryTags.TeamOptions, id: 'OPTIONS-false' },
          { type: QueryTags.TeamOptions, id: 'TEAM_OF_TEAMS-true' },
          { type: QueryTags.TeamOptions, id: 'TEAM_OF_TEAMS-false' },
          { type: QueryTags.ActivityLog, id: request.id },
        ]),
      },
    ),

    getTeamOptions: builder.query<BaseOptionType[], boolean>({
      queryFn: (includeInactive) =>
        fromApi(async () => {
          const [teams, teamsOfTeams] = await Promise.all([
            teamsGetList({ includeInactive: includeInactive }),
            teamsOfTeamsGetList({ includeInactive: includeInactive }),
          ])
          const teamsData = [
            ...(teams as TeamListItem[]),
            ...(teamsOfTeams as TeamListItem[]),
          ]
          const data: BaseOptionType[] = teamsData
            .sort((a, b) => a.name.localeCompare(b.name))
            .map((team) => ({
              label: team.name,
              value: team.id,
            }))
          return data
        }),
      providesTags: (result, error, includeInactive) => {
        const tags = [
          { type: QueryTags.TeamOptions, id: `OPTIONS-${includeInactive}` },
          QueryTags.TeamOptions,
        ]
        if (result) {
          result.forEach((option) => {
            tags.push({
              type: QueryTags.TeamOptions,
              id: option.value as string,
            })
          })
        }
        return tags
      },
    }),

    getTeamBacklog: builder.query<WorkItemBacklogItemDto[], string>({
      queryFn: (idOrCode: string) =>
        fromApi(() => teamsGetTeamBacklog(idOrCode)),
      providesTags: (result, error, arg) => [
        QueryTags.TeamBacklog,
        { type: QueryTags.TeamBacklog, id: arg },
        { type: QueryTags.TeamBacklog, id: `${arg}-list` },
      ],
      onQueryStarted: (idOrCode, { dispatch, getState, queryFulfilled }) =>
        backlogCounts.listRequested(idOrCode, queryFulfilled, () =>
          backlogAndCount(idOrCode, dispatch, getState),
        ),
    }),

    /** How many work items `getTeamBacklog` lists, without loading them. */
    getTeamBacklogCount: builder.query<number, string>({
      queryFn: (idOrCode) =>
        fromApi(async () => (await teamsGetTeamBacklogCount(idOrCode)).count),
      providesTags: (result, error, arg) => [
        QueryTags.TeamBacklog,
        { type: QueryTags.TeamBacklog, id: arg },
      ],
      onQueryStarted: (idOrCode, { dispatch, getState, queryFulfilled }) =>
        backlogCounts.countRequested(idOrCode, queryFulfilled, () =>
          backlogAndCount(idOrCode, dispatch, getState),
        ),
    }),

    getTeamWorkDistribution: builder.query<
      TeamWorkDistributionDto,
      GetTeamWorkDistributionRequest
    >({
      queryFn: (request) =>
        fromApi(async () => {
          const params = {
            From: request.from,
            To: request.to,
            Dimension: request.dimension,
            Measure: request.measure,
            Unestimated: request.unestimated,
            ThemeCounting: request.themeCounting,
            TeamRelationships: request.teamRelationships,
          }
          return request.teamType === 'team-of-teams'
            ? await teamsOfTeamsGetWorkDistribution(
                request.teamIdOrCode,
                params,
              )
            : await teamsGetTeamWorkDistribution(request.teamIdOrCode, params)
        }),
      // Built from synced work items, so it goes stale whenever the backlog does. By business
      // organization it follows changes of owner, and by current relationships closures and moves, which
      // reload owners too.
      providesTags: (result, error, arg) => [
        QueryTags.TeamBacklog,
        { type: QueryTags.TeamBacklog, id: arg.teamIdOrCode },
        ...(arg.dimension === WorkDistributionDimension.BusinessOrganization ||
        arg.teamRelationships === TeamRelationships.Current
          ? [QueryTags.RecordOwner]
          : []),
      ],
    }),

    getTeamBacklogHealth: builder.query<
      TeamBacklogHealthDto,
      GetTeamBacklogHealthRequest
    >({
      queryFn: ({ teamIdOrCode, lookbackDays, thresholds = {} }) =>
        fromApi(() =>
          teamsGetTeamBacklogHealth(teamIdOrCode, {
            LookbackDays: lookbackDays,
            StaleDays: thresholds.staleDays,
            OldProposedDays: thresholds.oldProposedDays,
            AgingWipPercentile: thresholds.agingWipPercentile,
            OversizedPercentile: thresholds.oversizedPercentile,
            ReadinessWindowWeeks: thresholds.readinessWindowWeeks,
            ReadinessFallbackItems: thresholds.readinessFallbackItems,
            AtRiskPercent: thresholds.atRiskPercent,
            UnhealthyPercent: thresholds.unhealthyPercent,
            RunwayAtRiskWeeks: thresholds.runwayAtRiskWeeks,
            RunwayUnhealthyWeeks: thresholds.runwayUnhealthyWeeks,
            RunwayTooLongWeeks: thresholds.runwayTooLongWeeks,
            NetFlowAtRisk: thresholds.netFlowAtRisk,
            NetFlowUnhealthy: thresholds.netFlowUnhealthy,
            WipLoadAtRisk: thresholds.wipLoadAtRisk,
            WipLoadUnhealthy: thresholds.wipLoadUnhealthy,
          }),
        ),
      // Graded from the backlog, so it goes stale whenever the backlog does.
      providesTags: (result, error, arg) => [
        QueryTags.TeamBacklog,
        { type: QueryTags.TeamBacklog, id: arg.teamIdOrCode },
      ],
    }),

    getTeamCycleTimeWorkItems: builder.query<
      CycleTimeWorkItemsDto,
      {
        idOrCode: string
        /** First day, in the team's time zone; with `to` left out too, the API picks the default range. */
        from?: CalendarDate
        /** Last day, included, in the team's time zone. */
        to?: CalendarDate
      }
    >({
      queryFn: ({ idOrCode, from, to }) =>
        fromApi(() =>
          teamsGetTeamCycleTimeWorkItems(idOrCode, {
            from,
            to,
          }),
        ),
      providesTags: (result, error, arg) => [
        QueryTags.TeamWorkItems,
        {
          type: QueryTags.TeamWorkItems,
          id: `${arg.idOrCode}-cycle-time-${arg.from ?? ''}-${arg.to ?? ''}`,
        },
      ],
    }),

    getTeamDependencies: builder.query<DependencyDto[], string>({
      queryFn: (id: string) => fromApi(() => teamsGetTeamDependencies(id)),
      providesTags: (result, error, arg) => [
        QueryTags.TeamDependency,
        { type: QueryTags.TeamDependency, id: arg },
      ],
    }),

    getTeamSprints: builder.query<SprintListDto[], string>({
      queryFn: (teamId: string) => fromApi(() => teamsGetSprints(teamId)),
      providesTags: (result, error, arg) => [
        QueryTags.TeamSprint,
        { type: QueryTags.TeamSprint, id: arg },
      ],
    }),

    getTeamSprintMetrics: builder.query<
      TeamSprintMetricsDto,
      { teamId: string; sprintWindow?: number }
    >({
      queryFn: ({ teamId, sprintWindow }) =>
        fromApi(() =>
          teamsGetSprintMetrics(teamId, {
            sprintWindow: sprintWindow,
          }),
        ),
      // A sprint's dates, type or scope changing changes which sprints count and what they report.
      providesTags: (result, error, arg) => [
        QueryTags.TeamSprint,
        { type: QueryTags.TeamSprint, id: arg.teamId },
        QueryTags.SprintScope,
        // The organization's sprint window decides how many sprints count.
        { type: QueryTags.SystemSettings, id: 'sprint-metrics' },
        // The team's operating model sets the unit, the zone and the commitment
        // point each sprint is measured with; a sprint with no model takes the
        // system time zone and the scheduling defaults.
        { type: QueryTags.TeamOperatingModel, id: arg.teamId },
        { type: QueryTags.SystemSettings, id: 'general' },
        { type: QueryTags.SystemSettings, id: 'scheduling' },
      ],
    }),

    getTeamCadenceMetrics: builder.query<
      TeamCadenceMetricsDto,
      { teamId: string; periodWindow?: number }
    >({
      queryFn: ({ teamId, periodWindow }) =>
        fromApi(() =>
          teamsGetCadenceMetrics(teamId, {
            periodWindow: periodWindow,
          }),
        ),
      providesTags: (result, error, arg) => [
        // The operating models set the cadence, zone and unit each period is measured in.
        { type: QueryTags.TeamOperatingModel, id: arg.teamId },
        // The organization's sprint window decides how many periods count.
        { type: QueryTags.SystemSettings, id: 'sprint-metrics' },
      ],
    }),

    getActiveSprint: builder.query<SprintDetailsDto | null, string>({
      // 404 is the API's answer for a team with no sprint in progress.
      queryFn: (id: string) =>
        fromApi(() => teamsGetActiveSprint(id).catch(nullWhenNotFound)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.ActiveSprint, id: arg },
      ],
    }),

    getTeamSprintOptions: builder.query<BaseOptionType[], string>({
      queryFn: (teamId: string) =>
        fromApi(async () => {
          const sprints = await teamsGetSprints(teamId)

          const data: BaseOptionType[] = sprints
            .sort((a, b) => a.name.localeCompare(b.name))
            .map((team) => ({
              label: team.name,
              value: team.id,
            }))

          return data
        }),
      providesTags: (result, error, arg) => [
        QueryTags.TeamSprintOption,
        { type: QueryTags.TeamSprintOption, id: arg },
      ],
    }),

    getFunctionalOrganizationChart: builder.query<
      FunctionalOrganizationChartDto,
      string | null | undefined
    >({
      queryFn: (asOfDate: string) =>
        fromApi(async () => {
          const date = asOfDate ? toInstant(new Date(asOfDate)) : undefined
          return await teamsGetFunctionalOrganizationChart({
            asOfDate: date,
          })
        }),
      providesTags: (result, error, arg) => [
        {
          type: QueryTags.FunctionalOrganizationChart,
          id: arg ?? undefined,
        },
      ],
    }),

    // TEAM OF TEAMS OPTIONS
    getTeamOfTeamsOptions: builder.query<OptionModel[], boolean>({
      queryFn: (includeInactive = false) =>
        fromApi(async () => {
          const teams = await teamsOfTeamsGetList({
            includeInactive: includeInactive,
          })
          const data: OptionModel[] = teams
            .sort((a, b) => a.name.localeCompare(b.name))
            .map((t) => ({
              value: t.id,
              label: t.isActive ? t.name : `${t.name} (Inactive)`,
            }))
          return data
        }),
      providesTags: (result, error, includeInactive) => {
        const tags = [
          {
            type: QueryTags.TeamOptions,
            id: `TEAM_OF_TEAMS-${includeInactive}`,
          },
          QueryTags.TeamOptions,
        ]
        if (result) {
          result.forEach((option) => {
            tags.push({ type: QueryTags.TeamOptions, id: option.value })
          })
        }
        return tags
      },
    }),

    // TEAM MEMBERSHIPS
    getTeamMemberships: builder.query<
      TeamMembershipDto[],
      { teamId: string; enabled?: boolean }
    >({
      queryFn: ({ teamId }) => fromApi(() => teamsGetTeamMemberships(teamId)),
      providesTags: (result, error, { teamId }) => [
        { type: QueryTags.TeamMembership, id: teamId },
        { type: QueryTags.TeamMembership, id: 'LIST' },
      ],
    }),

    getTeamOfTeamsMemberships: builder.query<
      TeamMembershipDto[],
      { teamId: string; enabled?: boolean }
    >({
      queryFn: ({ teamId }) =>
        fromApi(() => teamsOfTeamsGetTeamMemberships(teamId)),
      providesTags: (result, error, { teamId }) => [
        { type: QueryTags.TeamMembership, id: teamId },
        { type: QueryTags.TeamMembership, id: 'LIST' },
      ],
    }),

    // TEAM MEMBERSHIP MUTATIONS
    createTeamMembership: builder.mutation<
      null,
      { membership: AddTeamMembershipRequest; teamType: TeamTypeName }
    >({
      queryFn: ({ membership, teamType }) =>
        fromApi(async () => {
          if (teamType === 'Team') {
            await teamsAddTeamMembership(membership.teamId, membership)
          } else if (teamType === 'Team of Teams') {
            await teamsOfTeamsAddTeamMembership(membership.teamId, membership)
          } else {
            throw new Error(`Invalid team type: ${teamType}`)
          }
        }),
      invalidatesTags: unlessRefused((result, { membership }) => [
        ...hierarchyDependentTags,
        { type: QueryTags.TeamMembership, id: membership.teamId },
        { type: QueryTags.TeamMembership, id: membership.parentTeamId },
        { type: QueryTags.TeamMembership, id: 'LIST' },
        { type: QueryTags.ActivityLog, id: membership.teamId },
        { type: QueryTags.ActivityLog, id: membership.parentTeamId },
      ]),
    }),

    updateTeamMembership: builder.mutation<
      null,
      {
        membership: UpdateTeamMembershipRequest
        parentTeamId: string
        teamType: TeamTypeName
      }
    >({
      queryFn: ({ membership, teamType }) =>
        fromApi(async () => {
          if (teamType === 'Team') {
            await teamsUpdateTeamMembership(
              membership.teamId,
              membership.teamMembershipId,
              membership,
            )
          } else if (teamType === 'Team of Teams') {
            await teamsOfTeamsUpdateTeamMembership(
              membership.teamId,
              membership.teamMembershipId,
              membership,
            )
          } else {
            throw new Error(`Invalid team type: ${teamType}`)
          }
        }),
      invalidatesTags: unlessRefused((result, { membership, parentTeamId }) => [
        ...hierarchyDependentTags,
        { type: QueryTags.TeamMembership, id: membership.teamId },
        { type: QueryTags.TeamMembership, id: parentTeamId },
        { type: QueryTags.TeamMembership, id: 'LIST' },
        { type: QueryTags.ActivityLog, id: membership.teamId },
        { type: QueryTags.ActivityLog, id: parentTeamId },
      ]),
    }),

    deleteTeamMembership: builder.mutation<
      null,
      {
        teamMembershipId: string
        teamId: string
        parentTeamId: string
        teamType: TeamTypeName
      }
    >({
      queryFn: ({ teamMembershipId, teamId, teamType }) =>
        fromApi(async () => {
          if (teamType === 'Team') {
            await teamsRemoveTeamMembership(teamId, teamMembershipId)
          } else if (teamType === 'Team of Teams') {
            await teamsOfTeamsRemoveTeamMembership(teamId, teamMembershipId)
          } else {
            throw new Error(`Invalid team type: ${teamType}`)
          }
        }),
      invalidatesTags: unlessRefused((result, { teamId, parentTeamId }) => [
        ...hierarchyDependentTags,
        { type: QueryTags.TeamMembership, id: teamId },
        { type: QueryTags.TeamMembership, id: parentTeamId },
        { type: QueryTags.TeamMembership, id: 'LIST' },
        { type: QueryTags.ActivityLog, id: teamId },
        { type: QueryTags.ActivityLog, id: parentTeamId },
      ]),
    }),

    // TEAM RISKS
    getTeamRisks: builder.query<
      RiskListDto[],
      { id: string; includeClosed?: boolean; enabled?: boolean }
    >({
      queryFn: ({ id, includeClosed = false }) =>
        fromApi(() => teamsGetRisks(id, { includeClosed: includeClosed })),
      providesTags: (result, error, { id, includeClosed }) => [
        { type: QueryTags.TeamRisk, id: `${id}-${includeClosed}` },
        { type: QueryTags.TeamRisk, id: 'LIST' },
      ],
    }),

    getTeamOfTeamsRisks: builder.query<
      RiskListDto[],
      { id: string; includeClosed?: boolean; enabled?: boolean }
    >({
      queryFn: ({ id, includeClosed = false }) =>
        fromApi(() =>
          teamsOfTeamsGetRisks(id, {
            includeClosed: includeClosed,
          }),
        ),
      providesTags: (result, error, { id, includeClosed }) => [
        { type: QueryTags.TeamRisk, id: `${id}-${includeClosed}` },
        { type: QueryTags.TeamRisk, id: 'LIST' },
      ],
    }),

    getTeamOfTeamsDependencies: builder.query<DependencyDto[], string>({
      queryFn: (id) => fromApi(() => teamsOfTeamsGetDependencies(id)),
      providesTags: (result, error, arg) => [
        QueryTags.TeamDependency,
        { type: QueryTags.TeamDependency, id: arg },
      ],
    }),

    getTeamDependencyAnalysis: builder.query<
      TeamDependencyAnalysisDto,
      GetTeamDependencyAnalysisRequest
    >({
      queryFn: ({ teamType, teamIdOrCode, from, to }) =>
        fromApi(() =>
          teamType === 'team-of-teams'
            ? teamsOfTeamsGetDependencyAnalysis(teamIdOrCode, {
                From: from,
                To: to,
              })
            : teamsGetDependencyAnalysis(teamIdOrCode, {
                From: from,
                To: to,
              }),
        ),
      // Built from synced dependencies and work items, so it goes stale with either. Tagged by type only:
      // the request names the team by code, and an id-scoped invalidation would name it by its id.
      providesTags: [QueryTags.TeamDependency, QueryTags.TeamBacklog],
    }),

    // TEAM OPERATING MODELS
    getOperatingModelDefaults: builder.query<
      OperatingModelDefaultsDto,
      { teamId: string; teamType: TeamTypeName; startDate: string }
    >({
      queryFn: ({ teamId, teamType, startDate }) =>
        fromApi(async () => {
          const getDefaults =
            teamType === 'Team'
              ? teamsGetOperatingModelDefaults
              : teamsOfTeamsGetOperatingModelDefaults
          return await getDefaults(teamId, { startDate })
        }),
      // The zone comes from the parent's operating model through the team's
      // membership, or else the system time zone in the general settings; the
      // grace period comes from the scheduling settings.
      providesTags: (result, error, { teamId }) => [
        { type: QueryTags.SystemSettings, id: 'general' },
        { type: QueryTags.SystemSettings, id: 'scheduling' },
        { type: QueryTags.TeamMembership, id: teamId },
        { type: QueryTags.TeamOperatingModel, id: 'defaults' },
      ],
    }),

    getTeamOperatingModel: builder.query<
      TeamOperatingModelDetailsDto | null,
      { teamId: string; operatingModelId: string }
    >({
      // 404 is the API's answer for a team with no operating model defined.
      queryFn: ({ teamId, operatingModelId }) =>
        fromApi(() =>
          teamsGetOperatingModel(teamId, operatingModelId).catch(
            nullWhenNotFound,
          ),
        ),
      providesTags: (result, error, { teamId, operatingModelId }) => [
        { type: QueryTags.TeamOperatingModel, id: teamId },
        { type: QueryTags.TeamOperatingModel, id: operatingModelId },
      ],
    }),

    getTeamOperatingModelAsOf: builder.query<
      TeamOperatingModelDetailsDto | null,
      { teamId: string; asOfDate?: CalendarDate }
    >({
      // 404 is the API's answer for a team with no operating model in force.
      queryFn: ({ teamId, asOfDate }) =>
        fromApi(() =>
          teamsGetOperatingModelAsOf(teamId, {
            asOfDate: asOfDateParam(asOfDate),
          }).catch(nullWhenNotFound),
        ),
      providesTags: (result, error, { teamId }) => [
        { type: QueryTags.TeamOperatingModel, id: teamId },
      ],
    }),

    getTeamOperatingModels: builder.query<
      TeamOperatingModelDetailsDto[],
      string
    >({
      queryFn: (teamId) => fromApi(() => teamsGetOperatingModels(teamId)),
      providesTags: (result, error, teamId) => [
        { type: QueryTags.TeamOperatingModel, id: `${teamId}-history` },
      ],
    }),

    getTeamHasEverBeenScrum: builder.query<boolean, string>({
      queryFn: (teamId) => fromApi(() => teamsHasEverBeenScrum(teamId)),
      providesTags: (result, error, teamId) => [
        { type: QueryTags.TeamOperatingModel, id: `${teamId}-scrum` },
      ],
    }),

    setTeamOperatingModel: builder.mutation<
      string,
      { teamId: string; request: SetTeamOperatingModelRequest }
    >({
      queryFn: ({ teamId, request }) =>
        fromApi(() => teamsSetOperatingModel(teamId, request)),
      invalidatesTags: unlessRefused((result, { teamId }) => [
        { type: QueryTags.TeamOperatingModel, id: teamId },
        { type: QueryTags.TeamOperatingModel, id: `${teamId}-history` },
        { type: QueryTags.TeamOperatingModel, id: `${teamId}-scrum` },
        { type: QueryTags.ActivityLog, id: teamId },
        ...operatingModelDependentTags,
      ]),
    }),

    updateTeamOperatingModel: builder.mutation<
      null,
      {
        teamId: string
        operatingModelId: string
        request: UpdateTeamOperatingModelRequest
      }
    >({
      queryFn: ({ teamId, operatingModelId, request }) =>
        fromApi(async () => {
          await teamsUpdateOperatingModel(teamId, operatingModelId, request)
        }),
      invalidatesTags: unlessRefused((result, { teamId }) => [
        { type: QueryTags.TeamOperatingModel, id: teamId },
        { type: QueryTags.TeamOperatingModel, id: `${teamId}-history` },
        { type: QueryTags.TeamOperatingModel, id: `${teamId}-scrum` },
        { type: QueryTags.ActivityLog, id: teamId },
        ...operatingModelDependentTags,
      ]),
    }),

    deleteTeamOperatingModel: builder.mutation<
      null,
      { teamId: string; operatingModelId: string }
    >({
      queryFn: ({ teamId, operatingModelId }) =>
        fromApi(async () => {
          await teamsDeleteOperatingModel(teamId, operatingModelId)
        }),
      invalidatesTags: unlessRefused((result, { teamId }) => [
        { type: QueryTags.TeamOperatingModel, id: teamId },
        { type: QueryTags.TeamOperatingModel, id: `${teamId}-history` },
        { type: QueryTags.TeamOperatingModel, id: `${teamId}-scrum` },
        { type: QueryTags.ActivityLog, id: teamId },
        ...operatingModelDependentTags,
      ]),
    }),

    // TEAM OF TEAMS OPERATING MODELS
    getTeamOfTeamsOperatingModels: builder.query<
      TeamOfTeamsOperatingModelDetailsDto[],
      string
    >({
      queryFn: (teamId) =>
        fromApi(() => teamsOfTeamsGetOperatingModels(teamId)),
      providesTags: (result, error, teamId) => [
        { type: QueryTags.TeamOperatingModel, id: `${teamId}-history` },
      ],
    }),

    getTeamOfTeamsOperatingModel: builder.query<
      TeamOfTeamsOperatingModelDetailsDto,
      { teamId: string; operatingModelId: string }
    >({
      queryFn: ({ teamId, operatingModelId }) =>
        fromApi(() => teamsOfTeamsGetOperatingModel(teamId, operatingModelId)),
      providesTags: (result, error, { teamId, operatingModelId }) => [
        { type: QueryTags.TeamOperatingModel, id: teamId },
        { type: QueryTags.TeamOperatingModel, id: operatingModelId },
      ],
    }),

    setTeamOfTeamsOperatingModel: builder.mutation<
      string,
      { teamId: string; request: SetTeamOfTeamsOperatingModelRequest }
    >({
      queryFn: ({ teamId, request }) =>
        fromApi(() => teamsOfTeamsSetOperatingModel(teamId, request)),
      invalidatesTags: unlessRefused((result, { teamId }) => [
        { type: QueryTags.TeamOperatingModel, id: teamId },
        { type: QueryTags.TeamOperatingModel, id: `${teamId}-history` },
        { type: QueryTags.TeamOperatingModel, id: 'defaults' },
        { type: QueryTags.ActivityLog, id: teamId },
      ]),
    }),

    updateTeamOfTeamsOperatingModel: builder.mutation<
      null,
      {
        teamId: string
        operatingModelId: string
        request: UpdateTeamOfTeamsOperatingModelRequest
      }
    >({
      queryFn: ({ teamId, operatingModelId, request }) =>
        fromApi(async () => {
          await teamsOfTeamsUpdateOperatingModel(
            teamId,
            operatingModelId,
            request,
          )
        }),
      invalidatesTags: unlessRefused((result, { teamId }) => [
        { type: QueryTags.TeamOperatingModel, id: teamId },
        { type: QueryTags.TeamOperatingModel, id: `${teamId}-history` },
        { type: QueryTags.TeamOperatingModel, id: 'defaults' },
        { type: QueryTags.ActivityLog, id: teamId },
      ]),
    }),

    deleteTeamOfTeamsOperatingModel: builder.mutation<
      null,
      { teamId: string; operatingModelId: string }
    >({
      queryFn: ({ teamId, operatingModelId }) =>
        fromApi(async () => {
          await teamsOfTeamsDeleteOperatingModel(teamId, operatingModelId)
        }),
      invalidatesTags: unlessRefused((result, { teamId }) => [
        { type: QueryTags.TeamOperatingModel, id: teamId },
        { type: QueryTags.TeamOperatingModel, id: `${teamId}-history` },
        { type: QueryTags.TeamOperatingModel, id: 'defaults' },
        { type: QueryTags.ActivityLog, id: teamId },
      ]),
    }),

    getTeamDetails: builder.query<TeamDetailsDto, number>({
      queryFn: (key) => fromApi(() => teamsGetById(key)),
      providesTags: (result, error, key) => [
        { type: QueryTags.Team, id: String(key) },
      ],
    }),

    getTeamOfTeamsDetails: builder.query<TeamOfTeamsDetailsDto, number>({
      queryFn: (key) => fromApi(() => teamsOfTeamsGetById(key)),
      providesTags: (result, error, key) => [
        { type: QueryTags.Team, id: String(key) },
      ],
    }),

    // Returns only what the write returns: reading the team back could fail
    // after the save, and would then report a saved team as a failure.
    createTeam: builder.mutation<ObjectIdAndKey, CreateTeamFormValues>({
      queryFn: (newTeam) =>
        fromApi(() => {
          const request = {
            ...newTeam,
            activeDate: toCalendarDate(newTeam.activeDate),
            ownerStartsOn: newTeam.ownerStartsOn
              ? toCalendarDate(newTeam.ownerStartsOn)
              : undefined,
          }
          return newTeam.type === 'Team'
            ? teamsCreate(request)
            : teamsOfTeamsCreate(request)
        }),
      invalidatesTags: unlessRefused([
        // The organization that owns it lists it, and can no longer be deleted.
        QueryTags.RecordOwner,
        QueryTags.BusinessOrganization,
        { type: QueryTags.Team, id: 'LIST-true' },
        { type: QueryTags.Team, id: 'LIST-false' },
        { type: QueryTags.TeamOptions, id: 'OPTIONS-true' },
        { type: QueryTags.TeamOptions, id: 'OPTIONS-false' },
        { type: QueryTags.TeamOptions, id: 'TEAM_OF_TEAMS-true' },
        { type: QueryTags.TeamOptions, id: 'TEAM_OF_TEAMS-false' },
      ]),
    }),

    // The details page refetches through the Team tag; reading the team back
    // here could fail after the save and report a saved team as a failure.
    updateTeam: builder.mutation<null, EditTeamFormValues>({
      queryFn: (team) =>
        fromApi(() =>
          team.type === 'Team'
            ? teamsUpdate(team.id, team)
            : teamsOfTeamsUpdate(team.id, team),
        ),
      invalidatesTags: unlessRefused((result, team) => [
        // Every team: those beneath it name it as their parent, and as where
        // their owner is set.
        QueryTags.RecordOwner,
        QueryTags.Team,
        { type: QueryTags.TeamOptions, id: 'OPTIONS-true' },
        { type: QueryTags.TeamOptions, id: 'OPTIONS-false' },
        { type: QueryTags.TeamOptions, id: 'TEAM_OF_TEAMS-true' },
        { type: QueryTags.TeamOptions, id: 'TEAM_OF_TEAMS-false' },
        { type: QueryTags.ActivityLog, id: team.id },
        { type: QueryTags.ActivityLog, id: String(team.key) },
      ]),
    }),

    getTeamOperatingModelsForTeams: builder.query<
      TeamOperatingModelDetailsDto[],
      { teamIds: string[]; asOfDate?: CalendarDate }
    >({
      queryFn: ({ teamIds, asOfDate }) =>
        fromApi(() =>
          teamsGetOperatingModelsForTeams({
            teamIds: teamIds,
            asOfDate: asOfDateParam(asOfDate),
          }),
        ),
      providesTags: (result, error, { teamIds }) => {
        const tags = [
          {
            type: QueryTags.TeamOperatingModel,
            id: `BULK-${teamIds.join(',')}`,
          },
        ]
        teamIds.forEach((id) => {
          tags.push({ type: QueryTags.TeamOperatingModel, id })
        })
        return tags
      },
    }),

    getTeamActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          teamsGetActivities(String(idOrKey), {
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),

    getTeamOfTeamsActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          teamsOfTeamsGetActivities(String(idOrKey), {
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
  useGetTeamsQuery,
  useGetTeamDetailsQuery,
  useDeactivateTeamMutation,
  useDeactivateTeamOfTeamsMutation,
  useGetTeamOptionsQuery,
  useGetTeamBacklogQuery,
  useGetTeamBacklogCountQuery,
  useGetTeamBacklogHealthQuery,
  useGetTeamWorkDistributionQuery,
  useGetTeamCycleTimeWorkItemsQuery,
  useGetTeamDependenciesQuery,
  useGetTeamSprintsQuery,
  useGetTeamSprintMetricsQuery,
  useGetTeamCadenceMetricsQuery,
  useGetActiveSprintQuery,
  useGetTeamSprintOptionsQuery,
  useGetFunctionalOrganizationChartQuery,
  useGetTeamOfTeamsOptionsQuery,
  useGetTeamMembershipsQuery,
  useGetTeamOfTeamsMembershipsQuery,
  useCreateTeamMembershipMutation,
  useUpdateTeamMembershipMutation,
  useDeleteTeamMembershipMutation,
  useGetTeamRisksQuery,
  useGetTeamOfTeamsRisksQuery,
  useGetTeamOfTeamsDependenciesQuery,
  useGetTeamDependencyAnalysisQuery,
  // Operating Models
  useGetOperatingModelDefaultsQuery,
  useGetTeamOperatingModelQuery,
  useGetTeamOperatingModelAsOfQuery,
  useGetTeamOperatingModelsQuery,
  useGetTeamHasEverBeenScrumQuery,
  useSetTeamOperatingModelMutation,
  useUpdateTeamOperatingModelMutation,
  useDeleteTeamOperatingModelMutation,
  useGetTeamOperatingModelsForTeamsQuery,
  useGetTeamOfTeamsOperatingModelsQuery,
  useGetTeamOfTeamsOperatingModelQuery,
  useSetTeamOfTeamsOperatingModelMutation,
  useUpdateTeamOfTeamsOperatingModelMutation,
  useDeleteTeamOfTeamsOperatingModelMutation,
  useGetTeamOfTeamsDetailsQuery,
  useCreateTeamMutation,
  useUpdateTeamMutation,
  useGetTeamActivitiesQuery,
  useLazyGetTeamActivitiesQuery,
  useGetTeamOfTeamsActivitiesQuery,
  useLazyGetTeamOfTeamsActivitiesQuery,
} = teamApi

type ApiState = Parameters<
  ReturnType<typeof teamApi.endpoints.getTeamBacklog.select>
>[0]

/** A team's cached backlog and backlog count, and how to correct either. */
function backlogAndCount(
  idOrCode: string,
  // `any`, as RTK Query types it: naming the state would make the API's type circular.
  dispatch: ThunkDispatch<any, any, UnknownAction>,
  getState: () => unknown,
): CountedList {
  const state = getState() as ApiState
  return {
    list: teamApi.endpoints.getTeamBacklog.select(idOrCode)(state),
    count: teamApi.endpoints.getTeamBacklogCount.select(idOrCode)(state),
    setCount: (count) =>
      void dispatch(
        teamApi.util.upsertQueryData('getTeamBacklogCount', idOrCode, count),
      ),
    reloadList: () =>
      void dispatch(
        teamApi.util.invalidateTags([
          { type: QueryTags.TeamBacklog, id: `${idOrCode}-list` },
        ]),
      ),
  }
}
