import { apiSlice } from '../apiSlice'
import {
  AssignUserRolesRequest,
  CreateUserRequest,
  ManageRoleUsersRequest,
  PagedResponseOfActivityLogDto,
  UserDetailsDto,
  UserIdentityDto,
  UserRoleDto,
} from '@/src/services/api/wayd.schemas'
import {
  usersCancelProviderMigration,
  usersCancelTenantMigration,
  usersConvertToLocalAccount,
  usersCreateUser,
  usersGetActivities,
  usersGetEntraTenantIds,
  usersGetIdentityHistory,
  usersGetRoles,
  usersGetUser,
  usersGetUsers,
  usersManageRoleUsers,
  usersManageUserRoles,
  usersStageProviderMigration,
  usersStageSignInTenant,
  usersActivateUser,
  usersDeactivateUser,
  usersResetPassword,
  usersUnlockUser,
  usersUpdateUser,
} from '@/src/services/api/users'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import type { BaseOptionType } from 'antd/es/select'

/**
 * The tenant migration lists on a provider's page: the candidates show each
 * user's name, email and whether they are active, and both lists depend on
 * whether a user has a staged migration or an active identity. They are keyed
 * by provider, which a change to a user does not name.
 */
const tenantMigrationLists = [
  { type: QueryTags.TenantMigrationCandidates },
  { type: QueryTags.PendingTenantMigrations },
] as const

export const usersApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getUsers: builder.query<UserDetailsDto[], void>({
      queryFn: () =>
        fromApi(async () =>
          (await usersGetUsers()).sort((a, b) =>
            (a.userName ?? '').localeCompare(b.userName ?? ''),
          ),
        ),
      providesTags: () => [{ type: QueryTags.User, id: 'LIST' }],
    }),

    getUser: builder.query<UserDetailsDto, string>({
      queryFn: (id) => fromApi(() => usersGetUser(id)),
      providesTags: (result, error, id) => [{ type: QueryTags.User, id }],
    }),

    getEntraTenantIds: builder.query<string[], void>({
      queryFn: () => fromApi(() => usersGetEntraTenantIds()),
      // Provider edits change the allowlist.
      providesTags: () => [{ type: QueryTags.OidcProvider, id: 'LIST' }],
    }),

    getUserRoles: builder.query<
      UserRoleDto[],
      { id: string; includeUnassigned?: boolean }
    >({
      queryFn: (request) =>
        fromApi(() =>
          usersGetRoles(request.id, {
            includeUnassigned: request.includeUnassigned ?? false,
          }),
        ),
      providesTags: (result, error, arg) => [
        { type: QueryTags.UserRole, id: arg.id },
      ],
    }),

    manageUserRoles: builder.mutation<void, AssignUserRolesRequest>({
      queryFn: (request) =>
        fromApi(() => usersManageUserRoles(request.userId, request)),
      // A user's roles are listed on their record and on every role they joined
      // or left. Not the caller's profile: nobody may change their own roles.
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.UserRole, id: arg.userId },
        { type: QueryTags.User, id: arg.userId },
        { type: QueryTags.User, id: 'LIST' },
        { type: QueryTags.RoleUsers },
        { type: QueryTags.RoleUsersCount },
        { type: QueryTags.ActivityLog, id: arg.userId },
        // Taking a role away ends the admin access that rested on it.
        QueryTags.RecordedElevation,
      ]),
    }),

    manageRoleUsers: builder.mutation<void, ManageRoleUsersRequest>({
      queryFn: (request) => fromApi(() => usersManageRoleUsers(request)),
      // Invalidates even when refused: the server saves each user on its own,
      // so a 400 for one user can follow changes already made to others.
      // Every role's members grid lists each member's roles, so all of them.
      invalidatesTags: (result, error, arg) => [
        { type: QueryTags.RoleUsers },
        { type: QueryTags.RoleUsersCount, id: arg.roleId },
        { type: QueryTags.User, id: 'LIST' },
        ...[...arg.userIdsToAdd, ...arg.userIdsToRemove].flatMap((id) => [
          { type: QueryTags.User, id },
          { type: QueryTags.UserRole, id },
          { type: QueryTags.ActivityLog, id },
        ]),
        // Taking a role away ends the admin access that rested on it.
        QueryTags.RecordedElevation,
      ],
    }),

    updateUser: builder.mutation<
      void,
      {
        id: string
        firstName: string
        lastName: string
        email: string
        phoneNumber?: string
        employeeId?: string
      }
    >({
      queryFn: (request) => fromApi(() => usersUpdateUser(request.id, request)),
      // A user's name and email also show in the role members grids, the
      // tenant migration lists and, for the caller's own account, the profile.
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.User, id: arg.id },
        { type: QueryTags.User, id: 'LIST' },
        { type: QueryTags.UserOption, id: 'LIST' },
        { type: QueryTags.ActivityLog, id: arg.id },
        { type: QueryTags.RoleUsers },
        ...tenantMigrationLists,
        QueryTags.Profile,
      ]),
    }),

    createUser: builder.mutation<string, CreateUserRequest>({
      queryFn: (request) => fromApi(() => usersCreateUser(request)),
      // A new user is created with roles, so joins each role's members; a new
      // Entra user is staged for their first sign-in tenant.
      invalidatesTags: unlessRefused([
        { type: QueryTags.User, id: 'LIST' },
        { type: QueryTags.UserOption, id: 'LIST' },
        { type: QueryTags.RoleUsers },
        { type: QueryTags.RoleUsersCount },
        { type: QueryTags.PendingTenantMigrations },
      ]),
    }),

    resetUserPassword: builder.mutation<
      void,
      { userId: string; newPassword: string }
    >({
      queryFn: ({ userId, newPassword }) =>
        fromApi(() => usersResetPassword(userId, { newPassword })),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.User, id: arg.userId },
        { type: QueryTags.User, id: 'LIST' },
        { type: QueryTags.ActivityLog, id: arg.userId },
      ]),
    }),

    activateUser: builder.mutation<void, string>({
      queryFn: (userId) => fromApi(() => usersActivateUser(userId)),
      invalidatesTags: unlessRefused((result, userId) => [
        { type: QueryTags.User, id: userId },
        { type: QueryTags.User, id: 'LIST' },
        { type: QueryTags.UserOption, id: 'LIST' },
        { type: QueryTags.ActivityLog, id: userId },
        { type: QueryTags.RoleUsers },
        ...tenantMigrationLists,
      ]),
    }),

    deactivateUser: builder.mutation<void, string>({
      queryFn: (userId) => fromApi(() => usersDeactivateUser(userId)),
      invalidatesTags: unlessRefused((result, userId) => [
        // Deactivating someone ends their admin access.
        QueryTags.RecordedElevation,
        { type: QueryTags.User, id: userId },
        { type: QueryTags.User, id: 'LIST' },
        { type: QueryTags.UserOption, id: 'LIST' },
        { type: QueryTags.ActivityLog, id: userId },
        { type: QueryTags.RoleUsers },
        ...tenantMigrationLists,
      ]),
    }),

    unlockUser: builder.mutation<void, string>({
      queryFn: (userId) => fromApi(() => usersUnlockUser(userId)),
      invalidatesTags: unlessRefused((result, userId) => [
        { type: QueryTags.User, id: userId },
        { type: QueryTags.User, id: 'LIST' },
        { type: QueryTags.ActivityLog, id: userId },
      ]),
    }),

    getUserIdentityHistory: builder.query<UserIdentityDto[], string>({
      queryFn: (id) => fromApi(() => usersGetIdentityHistory(id)),
      providesTags: (result, error, id) => [
        { type: QueryTags.UserIdentityHistory, id },
      ],
    }),

    // Staging a tenant migration is a bulk action on the provider page (see
    // stageBulkTenantMigration in oidc-providers-api). Cancelling a single user's
    // pending migration stays here — there is no bulk-cancel equivalent.
    cancelTenantMigration: builder.mutation<void, string>({
      queryFn: (userId) => fromApi(() => usersCancelTenantMigration(userId)),
      invalidatesTags: unlessRefused((result, userId) => [
        { type: QueryTags.User, id: userId },
        { type: QueryTags.User, id: 'LIST' },
        { type: QueryTags.UserIdentityHistory, id: userId },
        { type: QueryTags.ActivityLog, id: userId },
        ...tenantMigrationLists,
      ]),
    }),

    stageProviderMigration: builder.mutation<
      void,
      { userId: string; targetProviderId: string }
    >({
      queryFn: ({ userId, targetProviderId }) =>
        fromApi(() =>
          usersStageProviderMigration(userId, { targetProviderId }),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.User, id: arg.userId },
        { type: QueryTags.User, id: 'LIST' },
        { type: QueryTags.UserIdentityHistory, id: arg.userId },
        { type: QueryTags.ActivityLog, id: arg.userId },
      ]),
    }),

    stageSignInTenant: builder.mutation<
      void,
      { userId: string; tenantId?: string }
    >({
      queryFn: ({ userId, tenantId }) =>
        fromApi(() => usersStageSignInTenant(userId, { tenantId })),
      // A staged tenant lists the user among the provider's active migrations.
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.User, id: arg.userId },
        { type: QueryTags.User, id: 'LIST' },
        { type: QueryTags.ActivityLog, id: arg.userId },
        { type: QueryTags.PendingTenantMigrations },
      ]),
    }),

    cancelProviderMigration: builder.mutation<void, string>({
      queryFn: (userId) => fromApi(() => usersCancelProviderMigration(userId)),
      invalidatesTags: unlessRefused((result, userId) => [
        { type: QueryTags.User, id: userId },
        { type: QueryTags.User, id: 'LIST' },
        { type: QueryTags.UserIdentityHistory, id: userId },
        { type: QueryTags.ActivityLog, id: userId },
      ]),
    }),

    convertToLocalAccount: builder.mutation<
      void,
      { userId: string; newPassword: string }
    >({
      queryFn: ({ userId, newPassword }) =>
        fromApi(() => usersConvertToLocalAccount(userId, { newPassword })),
      // Converting ends the user's external identity, which takes them off a
      // provider's tenant migration lists.
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.User, id: arg.userId },
        { type: QueryTags.User, id: 'LIST' },
        { type: QueryTags.UserIdentityHistory, id: arg.userId },
        { type: QueryTags.ActivityLog, id: arg.userId },
        ...tenantMigrationLists,
      ]),
    }),

    getUserActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() => usersGetActivities(String(idOrKey), { page, pageSize })),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),

    getUserOptions: builder.query<BaseOptionType[], void>({
      queryFn: () =>
        fromApi(async () =>
          (await usersGetUsers())
            .map((user) => ({
              label: user.isActive
                ? `${user.firstName} ${user.lastName}`
                : `${user.firstName} ${user.lastName} (Inactive)`,
              value: user.id,
            }))
            .sort((a, b) => a.label.localeCompare(b.label)),
        ),
      providesTags: () => [{ type: QueryTags.UserOption, id: 'LIST' }],
    }),
  }),
})

export const {
  useGetUsersQuery,
  useGetUserQuery,
  useGetEntraTenantIdsQuery,
  useGetUserRolesQuery,
  useManageUserRolesMutation,
  useManageRoleUsersMutation,
  useUpdateUserMutation,
  useCreateUserMutation,
  useResetUserPasswordMutation,
  useActivateUserMutation,
  useDeactivateUserMutation,
  useUnlockUserMutation,
  useGetUserIdentityHistoryQuery,
  useCancelTenantMigrationMutation,
  useStageProviderMigrationMutation,
  useStageSignInTenantMutation,
  useCancelProviderMigrationMutation,
  useConvertToLocalAccountMutation,
  useGetUserActivitiesQuery,
  useLazyGetUserActivitiesQuery,
  useGetUserOptionsQuery,
} = usersApi
