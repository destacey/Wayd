import {
  teamMemberRolesActivate,
  teamMemberRolesCreate,
  teamMemberRolesDeactivate,
  teamMemberRolesDelete,
  teamMemberRolesGetList,
  teamMemberRolesUpdate,
} from '@/src/services/api/team-member-roles'
import {
  CreateTeamMemberRoleRequest,
  TeamMemberRoleDto,
  UpdateTeamMemberRoleRequest,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'

export const teamMemberRolesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getTeamMemberRoles: builder.query<TeamMemberRoleDto[], boolean | undefined>(
      {
        queryFn: (includeInactive = false) =>
          fromApi(() =>
            teamMemberRolesGetList({
              includeInactive: includeInactive,
            }),
          ),
        providesTags: () => [{ type: QueryTags.TeamMemberRole, id: 'LIST' }],
      },
    ),
    createTeamMemberRole: builder.mutation<string, CreateTeamMemberRoleRequest>(
      {
        queryFn: (request) => fromApi(() => teamMemberRolesCreate(request)),
        invalidatesTags: unlessRefused(() => [
          { type: QueryTags.TeamMemberRole, id: 'LIST' },
        ]),
      },
    ),
    updateTeamMemberRole: builder.mutation<void, UpdateTeamMemberRoleRequest>({
      queryFn: (request) =>
        fromApi(() => teamMemberRolesUpdate(request.id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.TeamMemberRole, id: 'LIST' },
        { type: QueryTags.TeamMemberRole, id: arg.id },
      ]),
    }),
    deleteTeamMemberRole: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => teamMemberRolesDelete(id)),
      invalidatesTags: unlessRefused(() => [
        { type: QueryTags.TeamMemberRole, id: 'LIST' },
      ]),
    }),
    activateTeamMemberRole: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => teamMemberRolesActivate(id)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.TeamMemberRole, id: 'LIST' },
        { type: QueryTags.TeamMemberRole, id: arg },
      ]),
    }),
    deactivateTeamMemberRole: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => teamMemberRolesDeactivate(id)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.TeamMemberRole, id: 'LIST' },
        { type: QueryTags.TeamMemberRole, id: arg },
      ]),
    }),
  }),
})

export const {
  useGetTeamMemberRolesQuery,
  useCreateTeamMemberRoleMutation,
  useUpdateTeamMemberRoleMutation,
  useDeleteTeamMemberRoleMutation,
  useActivateTeamMemberRoleMutation,
  useDeactivateTeamMemberRoleMutation,
} = teamMemberRolesApi
