import {
  oidcProvidersCreate,
  oidcProvidersDelete,
  oidcProvidersGetActivities,
  oidcProvidersGetById,
  oidcProvidersGetList,
  oidcProvidersGetMigrationCandidates,
  oidcProvidersGetPendingMigrations,
  oidcProvidersStageBulkTenantMigration,
  oidcProvidersTestDiscovery,
  oidcProvidersUpdate,
} from '@/src/services/api/oidc-providers'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  BulkTenantMigrationResult,
  CreateOidcProviderRequest,
  OidcProviderDto,
  OidcProviderListItemDto,
  PagedResponseOfActivityLogDto,
  PendingTenantMigrationDto,
  StageBulkTenantMigrationRequest,
  TenantMigrationCandidateDto,
  TestOidcProviderDiscoveryResult,
  UpdateOidcProviderRequest,
} from '@/src/services/api/wayd.schemas'

export const oidcProvidersApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getOidcProviders: builder.query<OidcProviderListItemDto[], void>({
      queryFn: () => fromApi(() => oidcProvidersGetList()),
      providesTags: () => [{ type: QueryTags.OidcProvider, id: 'LIST' }],
    }),

    getOidcProvider: builder.query<OidcProviderDto, string>({
      queryFn: (id) => fromApi(() => oidcProvidersGetById(id)),
      providesTags: (result, error, id) => [
        { type: QueryTags.OidcProvider, id },
      ],
    }),

    createOidcProvider: builder.mutation<
      OidcProviderDto,
      CreateOidcProviderRequest
    >({
      queryFn: (request) => fromApi(() => oidcProvidersCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.OidcProvider, id: 'LIST' },
      ]),
    }),

    updateOidcProvider: builder.mutation<void, UpdateOidcProviderRequest>({
      queryFn: (request) =>
        fromApi(() => oidcProvidersUpdate(request.id, request)),
      // The candidates for a tenant migration must be on a tenant the provider
      // allows, so a change to its allowed tenants changes who is listed.
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.OidcProvider, id: 'LIST' },
        { type: QueryTags.OidcProvider, id: arg.id },
        { type: QueryTags.ActivityLog, id: arg.id },
        { type: QueryTags.TenantMigrationCandidates, id: arg.id },
      ]),
    }),

    deleteOidcProvider: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => oidcProvidersDelete(id)),
      // Not the provider's own tags: its page is leaving, and a refetch would
      // 404 and show the not-found page before the redirect lands.
      invalidatesTags: unlessRefused(() => [
        { type: QueryTags.OidcProvider, id: 'LIST' },
      ]),
    }),

    getOidcProviderActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          oidcProvidersGetActivities(String(idOrKey), { page, pageSize }),
        ),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),

    testOidcProviderDiscovery: builder.mutation<
      TestOidcProviderDiscoveryResult,
      string
    >({
      queryFn: (id) => fromApi(() => oidcProvidersTestDiscovery(id)),
    }),

    getTenantMigrationCandidates: builder.query<
      TenantMigrationCandidateDto[],
      { providerId: string; sourceTenantId: string }
    >({
      queryFn: ({ providerId, sourceTenantId }) =>
        fromApi(() =>
          oidcProvidersGetMigrationCandidates(providerId, { sourceTenantId }),
        ),
      providesTags: (result, error, arg) => [
        { type: QueryTags.TenantMigrationCandidates, id: arg.providerId },
      ],
    }),

    getPendingTenantMigrations: builder.query<
      PendingTenantMigrationDto[],
      string
    >({
      queryFn: (providerId) =>
        fromApi(() => oidcProvidersGetPendingMigrations(providerId)),
      providesTags: (result, error, providerId) => [
        { type: QueryTags.PendingTenantMigrations, id: providerId },
      ],
    }),

    stageBulkTenantMigration: builder.mutation<
      BulkTenantMigrationResult,
      { providerId: string; request: StageBulkTenantMigrationRequest }
    >({
      queryFn: ({ providerId, request }) =>
        fromApi(() =>
          oidcProvidersStageBulkTenantMigration(providerId, request),
        ),
      // Staging moves users from the candidate list onto the pending list, and
      // changes their pendingMigrationTenantId on the user records.
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.TenantMigrationCandidates, id: arg.providerId },
        { type: QueryTags.PendingTenantMigrations, id: arg.providerId },
        { type: QueryTags.User, id: 'LIST' },
        { type: QueryTags.UserOption, id: 'LIST' },
        ...arg.request.userIds.flatMap((id) => [
          { type: QueryTags.User, id },
          { type: QueryTags.ActivityLog, id },
        ]),
      ]),
    }),
  }),
})

export const {
  useGetOidcProvidersQuery,
  useGetOidcProviderQuery,
  useCreateOidcProviderMutation,
  useUpdateOidcProviderMutation,
  useDeleteOidcProviderMutation,
  useGetOidcProviderActivitiesQuery,
  useLazyGetOidcProviderActivitiesQuery,
  useTestOidcProviderDiscoveryMutation,
  useGetTenantMigrationCandidatesQuery,
  useGetPendingTenantMigrationsQuery,
  useStageBulkTenantMigrationMutation,
} = oidcProvidersApi
