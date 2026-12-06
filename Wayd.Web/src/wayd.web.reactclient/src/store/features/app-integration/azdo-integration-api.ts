import {
  AzdoConnectionTeamMappingsRequest,
  AzureDevOpsExistingWorkspaceDto,
  AzureDevOpsWorkspaceTeamDto,
  InitWorkspaceIntegrationRequest,
  TestAzureDevOpsConnectionRequest,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { fromApi, unlessRefused } from '../from-api'
import {
  azureDevOpsConnectionsGetConnectionTeams,
  azureDevOpsConnectionsGetExistingWorkspaces,
  azureDevOpsConnectionsInitWorkspaceIntegration,
  azureDevOpsConnectionsMapConnectionTeams,
  azureDevOpsConnectionsSetWorkspaceSync,
  azureDevOpsConnectionsSyncOrganizationConfiguration,
  azureDevOpsConnectionsAdoptWorkspace,
  azureDevOpsConnectionsTakeOverWorkspace,
  azureDevOpsConnectionsTestConfig,
} from '@/src/services/api/azure-dev-ops-connections'
import { QueryTags } from '../query-tags'

export interface GetAzdoConnectionTeamsRequest {
  connectionId: string
  workspaceId: string | null
}

export interface SetAzdoWorkspaceSyncRequest {
  connectionId: string
  workspaceExternalId: string
  isEnabled: boolean
}

export interface TakeOverAzdoWorkspaceRequest {
  connectionId: string
  workspaceExternalId: string
}

export const azdoIntegrationApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    syncAzdoConnectionOrganization: builder.mutation<void, string>({
      queryFn: async (connectionId) => {
        try {
          const data =
            await azureDevOpsConnectionsSyncOrganizationConfiguration(
              connectionId,
            )
          return { data }
        } catch (error) {
          console.error('API Error:', error)
          return { error }
        }
      },
      invalidatesTags: (result, error, arg) => {
        return [
          { type: QueryTags.AzdoConnectionDetail, id: arg },
          { type: QueryTags.ConnectionDetail, id: arg },
          { type: QueryTags.Connection, id: arg },
        ]
      },
    }),

    setAzdoWorkspaceSync: builder.mutation<void, SetAzdoWorkspaceSyncRequest>({
      queryFn: async (request) => {
        try {
          const data = await azureDevOpsConnectionsSetWorkspaceSync(
            request.connectionId,
            request.workspaceExternalId,
            { isEnabled: request.isEnabled },
          )
          return { data }
        } catch (error) {
          console.error('API Error:', error)
          return { error }
        }
      },
      invalidatesTags: (result, error, arg) => {
        return [
          { type: QueryTags.AzdoConnectionDetail, id: arg.connectionId },
          { type: QueryTags.ConnectionDetail, id: arg.connectionId },
          { type: QueryTags.Connection, id: arg.connectionId },
        ]
      },
    }),

    initAzdoConnectionWorkspace: builder.mutation<
      void,
      InitWorkspaceIntegrationRequest
    >({
      queryFn: async (request) => {
        try {
          const data = await azureDevOpsConnectionsInitWorkspaceIntegration(
            request.id,
            request,
          )
          return { data }
        } catch (error) {
          console.error('API Error:', error)
          return { error }
        }
      },
      invalidatesTags: (result, error, arg) => {
        return [
          { type: QueryTags.AzdoConnectionDetail, id: arg.id },
          { type: QueryTags.ConnectionDetail, id: arg.id },
          { type: QueryTags.Connection, id: arg.id },
        ]
      },
    }),

    // Tagged with the connection's detail so refreshing projects, setting one up or taking one over refetches it.
    getAzdoExistingWorkspaces: builder.query<
      AzureDevOpsExistingWorkspaceDto[],
      string
    >({
      queryFn: (connectionId) =>
        fromApi(() =>
          azureDevOpsConnectionsGetExistingWorkspaces(connectionId),
        ),
      providesTags: (result, error, arg) => [
        { type: QueryTags.AzdoConnectionDetail, id: arg },
      ],
    }),

    takeOverAzdoWorkspace: builder.mutation<void, TakeOverAzdoWorkspaceRequest>(
      {
        queryFn: (request) =>
          fromApi(() =>
            azureDevOpsConnectionsTakeOverWorkspace(
              request.connectionId,
              request.workspaceExternalId,
            ),
          ),
        // Every cached connection, not only this one: the take over also changes whichever connections held
        // the workspace, and the request does not name them.
        invalidatesTags: unlessRefused([
          QueryTags.AzdoConnectionDetail,
          QueryTags.ConnectionDetail,
          QueryTags.Connection,
        ]),
      },
    ),

    adoptAzdoWorkspace: builder.mutation<void, TakeOverAzdoWorkspaceRequest>({
      queryFn: (request) =>
        fromApi(() =>
          azureDevOpsConnectionsAdoptWorkspace(
            request.connectionId,
            request.workspaceExternalId,
          ),
        ),
      // The workspace goes back to being synced, so its own page changes as well as the connection's.
      invalidatesTags: unlessRefused([
        QueryTags.AzdoConnectionDetail,
        QueryTags.ConnectionDetail,
        QueryTags.Connection,
        QueryTags.Workspace,
      ]),
    }),

    getAzdoConnectionTeams: builder.query<
      AzureDevOpsWorkspaceTeamDto[],
      GetAzdoConnectionTeamsRequest
    >({
      queryFn: async (request: GetAzdoConnectionTeamsRequest) => {
        try {
          const data = await azureDevOpsConnectionsGetConnectionTeams(
            request.connectionId,
            { workspaceId: request.workspaceId ?? undefined },
          )
          return { data }
        } catch (error) {
          console.error('API Error:', error)
          return { error }
        }
      },
      providesTags: (result, error, arg) => [
        QueryTags.AzdoConnectionTeam,
        ...(result?.map(() => ({
          type: QueryTags.AzdoConnectionTeam,
          id: arg.connectionId,
        })) ?? []),
      ],
    }),

    mapAzdoConnectionTeams: builder.mutation<
      void,
      AzdoConnectionTeamMappingsRequest
    >({
      queryFn: async (request) => {
        try {
          const data = await azureDevOpsConnectionsMapConnectionTeams(
            request.connectionId,
            request,
          )
          return { data }
        } catch (error) {
          console.error('API Error:', error)
          return { error }
        }
      },
      invalidatesTags: (result, error, arg) => {
        return [{ type: QueryTags.AzdoConnectionTeam, id: arg.connectionId }]
      },
    }),

    testAzdoConfiguration: builder.mutation<
      void,
      TestAzureDevOpsConnectionRequest
    >({
      queryFn: async (request) => {
        try {
          const data = await azureDevOpsConnectionsTestConfig(request)
          return { data }
        } catch (error) {
          console.error('API Error:', error)
          return { error }
        }
      },
    }),
  }),
})

export const {
  useSyncAzdoConnectionOrganizationMutation,
  useSetAzdoWorkspaceSyncMutation,
  useInitAzdoConnectionWorkspaceMutation,
  useGetAzdoExistingWorkspacesQuery,
  useTakeOverAzdoWorkspaceMutation,
  useAdoptAzdoWorkspaceMutation,
  useGetAzdoConnectionTeamsQuery,
  useMapAzdoConnectionTeamsMutation,
  useTestAzdoConfigurationMutation,
} = azdoIntegrationApi
