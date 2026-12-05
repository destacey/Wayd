import { employeesGetTeamMemberships } from '@/src/services/api/employees'
import {
  teamsAddMember,
  teamsGetMembers,
  teamsRemoveMember,
  teamsUpdateMember,
} from '@/src/services/api/teams'
import {
  teamsOfTeamsAddMember,
  teamsOfTeamsGetMembers,
  teamsOfTeamsRemoveMember,
  teamsOfTeamsUpdateMember,
} from '@/src/services/api/teams-of-teams'
import {
  AddTeamMemberRequest,
  TeamMemberDto,
  UpdateTeamMemberRequest,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'

export type { TeamMemberDto }

export const teamMembersApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getTeamMembers: builder.query<TeamMemberDto[], { teamId: string }>({
      queryFn: ({ teamId }) => fromApi(() => teamsGetMembers(teamId)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.TeamMembership, id: `MEMBERS-${arg.teamId}` },
      ],
    }),

    addTeamMember: builder.mutation<
      void,
      { teamId: string; request: AddTeamMemberRequest }
    >({
      queryFn: ({ teamId, request }) =>
        fromApi(() => teamsAddMember(teamId, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.TeamMembership, id: `MEMBERS-${arg.teamId}` },
      ]),
    }),

    updateTeamMember: builder.mutation<
      void,
      { teamId: string; employeeId: string; request: UpdateTeamMemberRequest }
    >({
      queryFn: ({ teamId, employeeId, request }) =>
        fromApi(() => teamsUpdateMember(teamId, employeeId, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.TeamMembership, id: `MEMBERS-${arg.teamId}` },
      ]),
    }),

    removeTeamMember: builder.mutation<
      void,
      { teamId: string; employeeId: string }
    >({
      queryFn: ({ teamId, employeeId }) =>
        fromApi(() => teamsRemoveMember(teamId, employeeId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.TeamMembership, id: `MEMBERS-${arg.teamId}` },
      ]),
    }),

    getTeamOfTeamsMembers: builder.query<TeamMemberDto[], { teamId: string }>({
      queryFn: ({ teamId }) => fromApi(() => teamsOfTeamsGetMembers(teamId)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.TeamMembership, id: `MEMBERS-${arg.teamId}` },
      ],
    }),

    addTeamOfTeamsMember: builder.mutation<
      void,
      { teamId: string; request: AddTeamMemberRequest }
    >({
      queryFn: ({ teamId, request }) =>
        fromApi(() => teamsOfTeamsAddMember(teamId, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.TeamMembership, id: `MEMBERS-${arg.teamId}` },
      ]),
    }),

    updateTeamOfTeamsMember: builder.mutation<
      void,
      { teamId: string; employeeId: string; request: UpdateTeamMemberRequest }
    >({
      queryFn: ({ teamId, employeeId, request }) =>
        fromApi(() => teamsOfTeamsUpdateMember(teamId, employeeId, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.TeamMembership, id: `MEMBERS-${arg.teamId}` },
      ]),
    }),

    removeTeamOfTeamsMember: builder.mutation<
      void,
      { teamId: string; employeeId: string }
    >({
      queryFn: ({ teamId, employeeId }) =>
        fromApi(() => teamsOfTeamsRemoveMember(teamId, employeeId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.TeamMembership, id: `MEMBERS-${arg.teamId}` },
      ]),
    }),

    getEmployeeTeamMemberships: builder.query<
      TeamMemberDto[],
      { employeeId: string }
    >({
      queryFn: ({ employeeId }) =>
        fromApi(() => employeesGetTeamMemberships(employeeId)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.TeamMembership, id: `EMP-TEAMS-${arg.employeeId}` },
      ],
    }),
  }),
})

export const {
  useGetTeamMembersQuery,
  useAddTeamMemberMutation,
  useUpdateTeamMemberMutation,
  useRemoveTeamMemberMutation,
  useGetTeamOfTeamsMembersQuery,
  useAddTeamOfTeamsMemberMutation,
  useUpdateTeamOfTeamsMemberMutation,
  useRemoveTeamOfTeamsMemberMutation,
  useGetEmployeeTeamMembershipsQuery,
} = teamMembersApi
