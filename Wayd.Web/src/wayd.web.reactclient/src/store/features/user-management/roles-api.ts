import { apiSlice } from '../apiSlice'
import {
  CreateOrUpdateRoleRequest,
  RoleDto,
  RoleListDto,
  UpdateRolePermissionsRequest,
  UserDetailsDto,
} from '@/src/services/api/wayd.schemas'
import {
  rolesCreateOrUpdate,
  rolesDelete,
  rolesGetByIdWithPermissions,
  rolesGetList,
  rolesGetUsers,
  rolesGetUsersCount,
  rolesUpdatePermissions,
} from '@/src/services/api/roles'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'

export const rolesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getRoles: builder.query<RoleListDto[], void>({
      queryFn: () =>
        fromApi(async () =>
          (await rolesGetList()).sort((a, b) => a.name.localeCompare(b.name)),
        ),
      providesTags: (result = []) => [
        { type: QueryTags.Role, id: 'LIST' },
        ...result.map(({ id }) => ({ type: QueryTags.Role, id })),
      ],
    }),

    getRole: builder.query<RoleDto, string>({
      queryFn: (id) => fromApi(() => rolesGetByIdWithPermissions(id)),
      providesTags: (result, error, id) => [{ type: QueryTags.Role, id }],
    }),

    upsertRole: builder.mutation<string, CreateOrUpdateRoleRequest>({
      queryFn: (request) => fromApi(() => rolesCreateOrUpdate(request)),
      // Every user's roles list (with unassigned roles) shows each role by
      // name, and a user's record and every members grid name the roles they
      // hold, so a new role or a renamed one reaches all of them.
      invalidatesTags: unlessRefused((result, { id }) => [
        { type: QueryTags.Role, id: 'LIST' },
        ...(id ? [{ type: QueryTags.Role, id }] : []),
        { type: QueryTags.UserRole },
        { type: QueryTags.User },
        { type: QueryTags.RoleUsers },
        QueryTags.Profile,
      ]),
    }),

    updatePermissions: builder.mutation<void, UpdateRolePermissionsRequest>({
      queryFn: (request) =>
        fromApi(() =>
          rolesUpdatePermissions(request.roleId, {
            roleId: request.roleId,
            permissions: request.permissions,
          }),
        ),
      // Members' permissions come from their tokens, not from a cached query.
      // Taking one away ends the admin access that rested on it.
      invalidatesTags: unlessRefused((result, { roleId }) => [
        { type: QueryTags.Role, id: roleId },
        QueryTags.RecordedElevation,
      ]),
    }),

    getRoleUsers: builder.query<UserDetailsDto[], string>({
      queryFn: (id) =>
        fromApi(async () =>
          (await rolesGetUsers(id)).sort((a, b) =>
            (a.userName ?? '').localeCompare(b.userName ?? ''),
          ),
        ),
      providesTags: (result, error, arg) => [
        { type: QueryTags.RoleUsers, id: arg },
      ],
    }),

    getRoleUsersCount: builder.query<number, string>({
      queryFn: (id) => fromApi(() => rolesGetUsersCount(id)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.RoleUsersCount, id: arg },
      ],
    }),

    deleteRole: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => rolesDelete(id)),
      // The server refuses to delete a role anyone holds, so only the role
      // lists change: the roles page and each user's assignable roles. The
      // role's own tag is left alone: its page is leaving, and a refetch would
      // 404 and show the not-found page before the redirect lands.
      invalidatesTags: unlessRefused(() => [
        { type: QueryTags.Role, id: 'LIST' },
        { type: QueryTags.UserRole },
      ]),
    }),
  }),
})

export const {
  useGetRolesQuery,
  useGetRoleQuery,
  useUpsertRoleMutation,
  useUpdatePermissionsMutation,
  useGetRoleUsersQuery,
  useGetRoleUsersCountQuery,
  useDeleteRoleMutation,
} = rolesApi
