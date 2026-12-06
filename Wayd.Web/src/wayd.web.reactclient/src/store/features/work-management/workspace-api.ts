import {
  workspacesGet,
  workspacesGetChildWorkItems,
  workspacesGetList,
  workspacesGetMetrics,
  workspacesGetWorkItem,
  workspacesGetWorkItemDependencies,
  workspacesGetWorkItemProjectInfo,
  workspacesGetWorkItems,
  workspacesRelease,
  workspacesSearchWorkItems,
  workspacesUpdateWorkItemProject,
} from '@/src/services/api/workspaces'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  ScopedDependencyDto,
  UpdateWorkItemProjectRequest,
  WorkItemDetailsDto,
  WorkItemListDto,
  WorkItemProgressDailyRollupDto,
  WorkItemProjectInfoDto,
  WorkspaceDto,
  WorkspaceListDto,
  WorkTypeTier,
} from '@/src/services/api/wayd.schemas'

/**
 * What changes when a work item's project does: the project lists, the work items and their children,
 * searches that show each item's project, and forecasts built from a project's work items.
 */
export const projectLinkTags = [
  QueryTags.ProjectWorkItems,
  QueryTags.WorkItem,
  QueryTags.WorkItemChildren,
  QueryTags.WorkItemSearch,
  QueryTags.Forecast,
]

/** A work item search narrowed to one tier; a bare string searches every tier. */
export interface SearchWorkItemsArgs {
  query: string
  tier?: WorkTypeTier
}

export interface GetWorkItemRequest {
  idOrKey: string
  workItemKey: string
}

export interface GetChildWorkItemsRequest {
  idOrKey: string
  workItemKey: string
}

export interface GetMetricsRequest {
  idOrKey: string
  workItemKey: string
}

export const workspaceApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getWorkspaces: builder.query<WorkspaceListDto[], boolean>({
      queryFn: (includeInactive) =>
        fromApi(() =>
          workspacesGetList({
            includeInactive: includeInactive,
          }),
        ),
      providesTags: (result) => [
        QueryTags.Workspace,
        ...(result?.map(({ key }) => ({ type: QueryTags.Workspace, key })) ??
          []),
      ],
    }),
    getWorkspace: builder.query<WorkspaceDto, string>({
      queryFn: (idOrKey: string) => fromApi(() => workspacesGet(idOrKey)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.Workspace, id: arg }, // typically arg is the key
      ],
    }),
    getWorkItems: builder.query<WorkItemListDto[], string>({
      queryFn: (idOrKey: string) =>
        fromApi(() => workspacesGetWorkItems(idOrKey)),
      providesTags: (result) => [
        QueryTags.WorkItem,
        ...(result?.map(({ key }) => ({ type: QueryTags.WorkItem, key })) ??
          []),
      ],
    }),
    getWorkItem: builder.query<WorkItemDetailsDto, GetWorkItemRequest>({
      queryFn: (request: GetWorkItemRequest) =>
        fromApi(() =>
          workspacesGetWorkItem(request.idOrKey, request.workItemKey),
        ),
      providesTags: (result, error, arg) => [
        { type: QueryTags.WorkItem, id: arg.workItemKey }, // typically arg is the key
      ],
    }),
    getWorkItemProjectInfo: builder.query<
      WorkItemProjectInfoDto,
      GetWorkItemRequest
    >({
      queryFn: (request: GetWorkItemRequest) =>
        fromApi(() =>
          workspacesGetWorkItemProjectInfo(
            request.idOrKey,
            request.workItemKey,
          ),
        ),
      providesTags: (result, error, arg) => [
        { type: QueryTags.WorkItem, id: arg.workItemKey }, // typically arg is the key
      ],
    }),
    releaseWorkspace: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => workspacesRelease(id)),
      // The project's sprints are released too, and the connection lists the workspace as released.
      invalidatesTags: unlessRefused([
        QueryTags.Workspace,
        QueryTags.Sprint,
        QueryTags.AzdoConnectionDetail,
      ]),
    }),

    updateWorkItemProject: builder.mutation<
      void,
      {
        workspaceId: string
        request: UpdateWorkItemProjectRequest
        cacheKey: string
      }
    >({
      queryFn: ({ workspaceId, request }) =>
        fromApi(() =>
          workspacesUpdateWorkItemProject(
            workspaceId,
            request.workItemId,
            request,
          ),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        // TODO: there are a few more tags that need to be invalidated here
        { type: QueryTags.WorkItem, id: arg.cacheKey },
        { type: QueryTags.WorkItemChildren, id: arg.cacheKey },
        // Both the project it left and the one it joined, which the request does not name.
        ...projectLinkTags,
      ]),
    }),
    getChildWorkItems: builder.query<
      WorkItemListDto[],
      GetChildWorkItemsRequest
    >({
      queryFn: (request: GetChildWorkItemsRequest) =>
        fromApi(() =>
          workspacesGetChildWorkItems(request.idOrKey, request.workItemKey),
        ),
      providesTags: (result) => [
        QueryTags.WorkItemChildren,
        ...(result?.map(({ key }) => ({
          type: QueryTags.WorkItemChildren,
          key,
        })) ?? []),
      ],
    }),
    getWorkItemDependencies: builder.query<
      ScopedDependencyDto[],
      { workspaceIdOrKey: string; workItemKey: string }
    >({
      queryFn: ({ workspaceIdOrKey, workItemKey }) =>
        fromApi(() =>
          workspacesGetWorkItemDependencies(workspaceIdOrKey, workItemKey),
        ),
      providesTags: (result, error, { workItemKey }) => [
        QueryTags.WorkItemDependency,
        // Use workItemKey instead of id for cache invalidation
        ...(result?.map(() => ({
          type: QueryTags.WorkItemDependency,
          id: workItemKey,
        })) ?? []),
      ],
    }),
    getWorkItemMetrics: builder.query<
      WorkItemProgressDailyRollupDto[],
      GetMetricsRequest
    >({
      queryFn: (request: GetMetricsRequest) =>
        fromApi(() =>
          workspacesGetMetrics(request.idOrKey, request.workItemKey),
        ),
      providesTags: (result, error, arg) => [
        { type: QueryTags.WorkItemMetrics, id: arg.workItemKey },
      ],
    }),
    searchWorkItems: builder.query<
      WorkItemListDto[],
      string | SearchWorkItemsArgs
    >({
      queryFn: (arg) => {
        const { query, tier } =
          typeof arg === 'string' ? { query: arg, tier: undefined } : arg
        return fromApi(() =>
          workspacesSearchWorkItems({
            query: query,
            top: 50,
            tier: tier,
          }),
        )
      },
      providesTags: (result) => [
        QueryTags.WorkItemSearch,
        ...(result?.map(({ key }) => ({
          type: QueryTags.WorkItemSearch,
          key,
        })) ?? []),
      ],
    }),
  }),
})

export const {
  useGetWorkspacesQuery,
  useGetWorkspaceQuery,
  useGetWorkItemsQuery,
  useGetWorkItemQuery,
  useGetWorkItemProjectInfoQuery,
  useUpdateWorkItemProjectMutation,
  useReleaseWorkspaceMutation,
  useGetChildWorkItemsQuery,
  useGetWorkItemDependenciesQuery,
  useGetWorkItemMetricsQuery,
  useSearchWorkItemsQuery,
} = workspaceApi
