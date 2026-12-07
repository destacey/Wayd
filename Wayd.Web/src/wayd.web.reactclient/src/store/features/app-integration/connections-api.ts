import { toInstant } from '@/src/utils/instant'
import {
  ConnectionDetailsDto,
  ConnectionInitResult,
  ConnectionListDto,
  ConnectorListDto,
  CreateConnectionRequest,
  ExternalIdentityMappingDto,
  PagedResponseOfActivityLogDto,
  SyncRunDetailsDto,
  SyncRunListDto,
  SyncType,
  UpdateConnectionRequest,
  UpdateConnectionIdentityMappingRequest,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { fromApi, unlessRefused } from '../from-api'
import { QueryTags } from '../query-tags'
import {
  connectionsActivateConnection,
  connectionsCreateConnection,
  connectionsDeactivateConnection,
  connectionsDeleteConnection,
  connectionsGetActivities,
  connectionsGetConnection,
  connectionsGetConnectionIdentities,
  connectionsGetConnections,
  connectionsGetConnectors,
  connectionsGetSyncRun,
  connectionsGetSyncRuns,
  connectionsInitConnection,
  connectionsRunSync,
  connectionsTestCommunicationConnection,
  connectionsUpdateConnection,
  connectionsUpdateConnectionIdentity,
  connectionsVerifyTeamsCommunicationConnection,
} from '@/src/services/api/connections'

export interface GetConnectionIdentitiesRequest {
  connectionId: string
  unmappedOnly?: boolean
}

/** The tag of every connections list, with or without disabled ones. */
const CONNECTION_LIST = { type: QueryTags.Connection, id: 'LIST' } as const

/**
 * What a change to one connection's own record reaches: its row in the list,
 * its details (which include whether it can sync) and its activity.
 */
const connectionRecord = (id: string) => [
  { type: QueryTags.Connection, id },
  { type: QueryTags.ConnectionDetail, id },
  { type: QueryTags.ActivityLog, id },
]

export const connectionsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getConnections: builder.query<ConnectionListDto[], boolean>({
      queryFn: (includeDisabled = false) =>
        fromApi(() => connectionsGetConnections({ includeDisabled })),
      providesTags: (result) => [
        CONNECTION_LIST,
        ...(result?.map(({ id }) => ({ type: QueryTags.Connection, id })) ??
          []),
      ],
    }),

    getConnection: builder.query<ConnectionDetailsDto, string>({
      queryFn: (id) => fromApi(() => connectionsGetConnection(id)),
      providesTags: (result, error, id) => [
        { type: QueryTags.ConnectionDetail, id },
        { type: QueryTags.Connection, id },
      ],
    }),

    getConnectors: builder.query<ConnectorListDto[], void>({
      queryFn: () => fromApi(() => connectionsGetConnectors()),
      providesTags: () => [{ type: QueryTags.Connectors, id: 'LIST' }],
    }),

    createConnection: builder.mutation<string, CreateConnectionRequest>({
      queryFn: (request) => fromApi(() => connectionsCreateConnection(request)),
      // A Teams connection decides whether an incident may offer a Teams chat.
      invalidatesTags: unlessRefused([
        CONNECTION_LIST,
        { type: QueryTags.Incident },
      ]),
    }),

    updateConnection: builder.mutation<void, UpdateConnectionRequest>({
      queryFn: (request) =>
        fromApi(() => connectionsUpdateConnection(request.id, request)),
      // A changed organization or tenant can link the connection to another
      // outside system, which changes the projects that already have a
      // workspace and the identities it lists. Other connections to the same
      // system show its name in the list, and in their projects as the one
      // holding a workspace.
      invalidatesTags: unlessRefused((result, { id }) => [
        ...connectionRecord(id),
        CONNECTION_LIST,
        QueryTags.AzdoConnectionDetail,
        { type: QueryTags.ConnectionIdentity, id },
        { type: QueryTags.Incident },
      ]),
    }),

    deleteConnection: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => connectionsDeleteConnection(id)),
      // Not the connection's own tags: its page is still mounted until the
      // redirect lands, and a refetch would 404 and flash not-found.
      invalidatesTags: unlessRefused([
        CONNECTION_LIST,
        { type: QueryTags.Incident },
      ]),
      // Another connection to the same organization may now list one of its
      // projects as having a workspace. The deleted one's own projects check
      // is left alone: it would be refused and show a failure until the
      // redirect lands.
      onQueryStarted: async (id, { dispatch, getState, queryFulfilled }) => {
        const deleted = await queryFulfilled.then(
          () => true,
          () => false,
        )
        if (!deleted) return
        const others = apiSlice.util
          .selectInvalidatedBy(getState(), [QueryTags.AzdoConnectionDetail])
          .map(({ originalArgs }) => originalArgs as string)
          .filter((connectionId) => connectionId !== id)
          .map((connectionId) => ({
            type: QueryTags.AzdoConnectionDetail,
            id: connectionId,
          }))
        dispatch(apiSlice.util.invalidateTags(others))
      },
    }),

    activateConnection: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => connectionsActivateConnection(id)),
      // Active state decides whether incidents offer a Teams chat, and whether
      // the list without disabled connections includes it.
      invalidatesTags: unlessRefused((result, id) => [
        ...connectionRecord(id),
        CONNECTION_LIST,
        { type: QueryTags.Incident },
      ]),
    }),

    deactivateConnection: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => connectionsDeactivateConnection(id)),
      invalidatesTags: unlessRefused((result, id) => [
        ...connectionRecord(id),
        CONNECTION_LIST,
        { type: QueryTags.Incident },
      ]),
    }),

    getSyncRuns: builder.query<
      SyncRunListDto[],
      { connectionId: string; sinceIso?: string }
    >({
      queryFn: ({ connectionId, sinceIso }) =>
        fromApi(() =>
          connectionsGetSyncRuns(connectionId, {
            since: sinceIso ? toInstant(new Date(sinceIso)) : undefined,
          }),
        ),
      providesTags: (result, error, { connectionId }) => [
        { type: QueryTags.SyncRun, id: connectionId },
      ],
    }),

    // Only queues the sync: its run is recorded when the job starts, after
    // this returns, so there is nothing yet to refetch. The sync history polls
    // for it instead.
    runSync: builder.mutation<
      void,
      { connectionId: string; syncType?: SyncType }
    >({
      queryFn: ({ connectionId, syncType }) =>
        fromApi(() => connectionsRunSync(connectionId, { syncType })),
    }),

    // The probe records its result on the connection, valid or not, and
    // answers success either way: a refusal means it never ran.
    initConnection: builder.mutation<ConnectionInitResult, string>({
      queryFn: (id) => fromApi(() => connectionsInitConnection(id)),
      invalidatesTags: unlessRefused((result, id) => connectionRecord(id)),
    }),

    // Creates a chat and an event in Microsoft Teams and changes nothing Wayd
    // holds.
    testCommunicationConnection: builder.mutation<void, { id: string }>({
      queryFn: ({ id }) =>
        fromApi(() => connectionsTestCommunicationConnection(id)),
    }),

    // Checks credentials before a connection exists, so nothing is cached.
    verifyTeamsConnection: builder.mutation<
      void,
      {
        tenantId: string
        clientId: string
        clientSecret: string
      }
    >({
      queryFn: (request) =>
        fromApi(() => connectionsVerifyTeamsCommunicationConnection(request)),
    }),

    getConnectionIdentities: builder.query<
      ExternalIdentityMappingDto[],
      GetConnectionIdentitiesRequest
    >({
      queryFn: ({ connectionId, unmappedOnly }) =>
        fromApi(() =>
          connectionsGetConnectionIdentities(connectionId, { unmappedOnly }),
        ),
      providesTags: (result, error, arg) => [
        { type: QueryTags.ConnectionIdentity, id: arg.connectionId },
      ],
    }),

    updateConnectionIdentity: builder.mutation<
      void,
      UpdateConnectionIdentityMappingRequest
    >({
      queryFn: (request) =>
        fromApi(() =>
          connectionsUpdateConnectionIdentity(request.connectionId, request),
        ),
      // Every connection's list, not only this one's: an identity belongs to
      // the outside system, and each connection to that system lists it. The
      // work items the identity is named on are repointed by a background job,
      // so nothing else the client holds has changed yet.
      invalidatesTags: unlessRefused([QueryTags.ConnectionIdentity]),
    }),

    getConnectionActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          connectionsGetActivities(String(idOrKey), { page, pageSize }),
        ),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),

    getSyncRun: builder.query<SyncRunDetailsDto, string>({
      queryFn: (syncRunId) => fromApi(() => connectionsGetSyncRun(syncRunId)),
      providesTags: (result, error, syncRunId) => [
        { type: QueryTags.SyncRunDetail, id: syncRunId },
      ],
    }),
  }),
})

export const {
  useGetConnectionsQuery,
  useGetConnectionQuery,
  useGetConnectorsQuery,
  useCreateConnectionMutation,
  useUpdateConnectionMutation,
  useDeleteConnectionMutation,
  useActivateConnectionMutation,
  useDeactivateConnectionMutation,
  useGetSyncRunsQuery,
  useGetSyncRunQuery,
  useRunSyncMutation,
  useInitConnectionMutation,
  useTestCommunicationConnectionMutation,
  useVerifyTeamsConnectionMutation,
  useGetConnectionIdentitiesQuery,
  useUpdateConnectionIdentityMutation,
  useGetConnectionActivitiesQuery,
  useLazyGetConnectionActivitiesQuery,
} = connectionsApi
