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

/**
 * What refreshing one connection's organization configuration reaches: its
 * projects, processes and teams on its page and in the list, which of its
 * projects already have a workspace, and the workspaces whose project moved to
 * another process.
 */
const connectionConfiguration = (id: string) => [
  { type: QueryTags.AzdoConnectionDetail, id },
  { type: QueryTags.ConnectionDetail, id },
  { type: QueryTags.Connection, id },
  { type: QueryTags.AzdoConnectionTeam, id },
  QueryTags.Workspace,
]

/**
 * Setting up, taking over or adopting a project first refreshes the
 * connection's organization and may create its work process, each in its own
 * save, and only then can fail. So these refetch even when refused, and reach
 * the workspaces and work processes Work Management shows, and the activity of
 * the connections a take over moves the workspace between.
 */
const projectSetup = [
  QueryTags.AzdoConnectionDetail,
  QueryTags.ConnectionDetail,
  QueryTags.Connection,
  QueryTags.AzdoConnectionTeam,
  QueryTags.Workspace,
  QueryTags.WorkProcess,
  QueryTags.ActivityLog,
]

export const azdoIntegrationApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    syncAzdoConnectionOrganization: builder.mutation<void, string>({
      queryFn: (connectionId) =>
        fromApi(() =>
          azureDevOpsConnectionsSyncOrganizationConfiguration(connectionId),
        ),
      // Not unlessRefused: a connection that predates the organization's
      // system id is linked to it in a save of its own before the refresh can
      // fail.
      invalidatesTags: (result, error, connectionId) =>
        connectionConfiguration(connectionId),
    }),

    setAzdoWorkspaceSync: builder.mutation<void, SetAzdoWorkspaceSyncRequest>({
      queryFn: (request) =>
        fromApi(() =>
          azureDevOpsConnectionsSetWorkspaceSync(
            request.connectionId,
            request.workspaceExternalId,
            { isEnabled: request.isEnabled },
          ),
        ),
      invalidatesTags: unlessRefused((result, { connectionId }) => [
        { type: QueryTags.ConnectionDetail, id: connectionId },
        { type: QueryTags.Connection, id: connectionId },
      ]),
    }),

    // See projectSetup for why a refusal refetches too.
    initAzdoConnectionWorkspace: builder.mutation<
      void,
      InitWorkspaceIntegrationRequest
    >({
      queryFn: (request) =>
        fromApi(() =>
          azureDevOpsConnectionsInitWorkspaceIntegration(request.id, request),
        ),
      invalidatesTags: projectSetup,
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

    // Every cached connection, not only this one: the take over also changes
    // whichever connection held the workspace, and the request does not name
    // it. See projectSetup for why a refusal refetches too.
    takeOverAzdoWorkspace: builder.mutation<void, TakeOverAzdoWorkspaceRequest>(
      {
        queryFn: (request) =>
          fromApi(() =>
            azureDevOpsConnectionsTakeOverWorkspace(
              request.connectionId,
              request.workspaceExternalId,
            ),
          ),
        invalidatesTags: projectSetup,
      },
    ),

    // See projectSetup for why a refusal refetches too.
    adoptAzdoWorkspace: builder.mutation<void, TakeOverAzdoWorkspaceRequest>({
      queryFn: (request) =>
        fromApi(() =>
          azureDevOpsConnectionsAdoptWorkspace(
            request.connectionId,
            request.workspaceExternalId,
          ),
        ),
      invalidatesTags: projectSetup,
    }),

    getAzdoConnectionTeams: builder.query<
      AzureDevOpsWorkspaceTeamDto[],
      GetAzdoConnectionTeamsRequest
    >({
      queryFn: ({ connectionId, workspaceId }) =>
        fromApi(() =>
          azureDevOpsConnectionsGetConnectionTeams(connectionId, {
            workspaceId: workspaceId ?? undefined,
          }),
        ),
      providesTags: (result, error, { connectionId }) => [
        { type: QueryTags.AzdoConnectionTeam, id: connectionId },
      ],
    }),

    mapAzdoConnectionTeams: builder.mutation<
      void,
      AzdoConnectionTeamMappingsRequest
    >({
      queryFn: (request) =>
        fromApi(() =>
          azureDevOpsConnectionsMapConnectionTeams(
            request.connectionId,
            request,
          ),
        ),
      // The mappings are the connection's own, and its details carry them.
      // Work Management reads them only when the next sync assigns work items
      // to teams, so none of its pages change yet.
      invalidatesTags: unlessRefused((result, { connectionId }) => [
        { type: QueryTags.AzdoConnectionTeam, id: connectionId },
        { type: QueryTags.ConnectionDetail, id: connectionId },
      ]),
    }),

    // Tries the credentials typed into the form and saves nothing.
    testAzdoConfiguration: builder.mutation<
      void,
      TestAzureDevOpsConnectionRequest
    >({
      queryFn: (request) =>
        fromApi(() => azureDevOpsConnectionsTestConfig(request)),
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
