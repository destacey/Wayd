import {
  teamsGetAllocationProposal,
  teamsGetCapacity,
  teamsGetCapacityReport,
} from '@/src/services/api/teams'
import {
  teamsOfTeamsGetAllocationProposal,
  teamsOfTeamsGetCapacity,
  teamsOfTeamsGetCapacityReport,
} from '@/src/services/api/teams-of-teams'
import { teamsGetCapacityPlan } from '@/src/services/api/teams'
import {
  teamsOfTeamsGetCapacityPlan,
  teamsOfTeamsGetCapacityRollup,
} from '@/src/services/api/teams-of-teams'
import {
  CapacityMeasuresDto,
  CapacityReportInterval,
  TeamAllocationProposalDto,
  TeamAllocationProposalRowDto,
  TeamCapacityAllocationDto,
  TeamCapacityDto,
  TeamCapacityPersonDto,
  TeamCapacityPlanDto,
  TeamCapacityReportDto,
  TeamCapacityReportLineDto,
  TeamCapacityReportPersonDto,
  TeamCapacityReportRoleDto,
  TeamCapacityReportTeamDto,
  TeamCapacityRoleDto,
  TeamCapacityRollupDto,
  TeamCapacityRollupNodeDto,
  TeamCapacityTimeAwayDto,
  TeamDayOffDto,
} from '@/src/services/api/wayd.schemas'
import { CalendarDate, teamDayOffParam } from '@/src/utils'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi } from '../from-api'

export { CapacityReportInterval }

export type {
  CapacityMeasuresDto,
  TeamCapacityReportDto,
  TeamCapacityReportLineDto,
  TeamCapacityReportPersonDto,
  TeamCapacityReportRoleDto,
  TeamCapacityReportTeamDto,
  TeamAllocationProposalDto,
  TeamAllocationProposalRowDto,
  TeamCapacityAllocationDto,
  TeamCapacityDto,
  TeamCapacityPersonDto,
  TeamCapacityPlanDto,
  TeamCapacityRoleDto,
  TeamCapacityRollupDto,
  TeamCapacityRollupNodeDto,
  TeamCapacityTimeAwayDto,
}

/** Which of the two team endpoints a capacity read goes to. */
export type CapacityTeamType = 'Team' | 'TeamOfTeams'

const endpointsFor = (teamType: CapacityTeamType) =>
  teamType === 'Team'
    ? {
        getCapacity: teamsGetCapacity,
        getCapacityReport: teamsGetCapacityReport,
        getAllocationProposal: teamsGetAllocationProposal,
      }
    : {
        getCapacity: teamsOfTeamsGetCapacity,
        getCapacityReport: teamsOfTeamsGetCapacityReport,
        getAllocationProposal: teamsOfTeamsGetAllocationProposal,
      }

export const teamCapacityApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getTeamCapacity: builder.query<
      TeamCapacityDto,
      {
        teamId: string
        teamType: CapacityTeamType
        from: CalendarDate
        to: CalendarDate
      }
    >({
      queryFn: ({ teamId, teamType, from, to }) =>
        fromApi(() =>
          endpointsFor(teamType).getCapacity(teamId, {
            from,
            to,
          }),
        ),
      providesTags: (result, error, arg) => [
        { type: QueryTags.TeamCapacity, id: arg.teamId },
      ],
    }),

    getTeamCapacityPlan: builder.query<
      TeamCapacityPlanDto,
      {
        teamId: string
        teamType: CapacityTeamType
        from: CalendarDate
        to: CalendarDate
        /** Days the whole team is off for some or all of, such as a sprint's team days off. */
        daysOff?: TeamDayOffDto[]
      }
    >({
      queryFn: ({ teamId, teamType, from, to, daysOff }) =>
        fromApi(async () => {
          return teamType === 'Team'
            ? await teamsGetCapacityPlan(teamId, {
                from: from,
                to: to,
                daysOff: daysOff?.map(teamDayOffParam),
              })
            : await teamsOfTeamsGetCapacityPlan(teamId, {
                from: from,
                to: to,
              })
        }),
      providesTags: (result, error, arg) => [
        { type: QueryTags.TeamCapacity, id: arg.teamId },
      ],
    }),

    getTeamOfTeamsCapacityRollup: builder.query<
      TeamCapacityRollupDto,
      { teamId: string; from: CalendarDate; to: CalendarDate }
    >({
      queryFn: ({ teamId, from, to }) =>
        fromApi(() =>
          teamsOfTeamsGetCapacityRollup(teamId, {
            from: from,
            to: to,
          }),
        ),
      // The rollup is made of the allocations of every team beneath this one
      // and of which teams those are, so a change to either refetches it.
      providesTags: (result, error, arg) => [
        { type: QueryTags.TeamCapacity, id: arg.teamId },
        { type: QueryTags.TeamMembership, id: 'LIST' },
      ],
    }),

    getTeamCapacityReport: builder.query<
      TeamCapacityReportDto,
      {
        teamId: string
        teamType: CapacityTeamType
        from: CalendarDate
        to: CalendarDate
        interval?: CapacityReportInterval
      }
    >({
      queryFn: ({ teamId, teamType, from, to, interval }) =>
        fromApi(() =>
          endpointsFor(teamType).getCapacityReport(teamId, {
            from,
            to,
            interval,
          }),
        ),
      // A team of teams' report is made of the allocations of every team
      // beneath it and of which teams those are, so a change to either
      // refetches it.
      providesTags: (result, error, arg) => [
        { type: QueryTags.TeamCapacity, id: arg.teamId },
        { type: QueryTags.TeamMembership, id: 'LIST' },
      ],
    }),

    getTeamAllocationProposal: builder.query<
      TeamAllocationProposalDto,
      { teamId: string; teamType: CapacityTeamType; from: CalendarDate }
    >({
      queryFn: ({ teamId, teamType, from }) =>
        fromApi(() =>
          endpointsFor(teamType).getAllocationProposal(teamId, {
            from,
          }),
        ),
      providesTags: (result, error, arg) => [
        { type: QueryTags.TeamCapacity, id: arg.teamId },
      ],
    }),
  }),
})

export const {
  useGetTeamCapacityQuery,
  useGetTeamCapacityPlanQuery,
  useGetTeamOfTeamsCapacityRollupQuery,
  useGetTeamCapacityReportQuery,
  useGetTeamAllocationProposalQuery,
} = teamCapacityApi
