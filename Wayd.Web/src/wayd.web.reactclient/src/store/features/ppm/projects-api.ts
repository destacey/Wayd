import {
  projectsActivate,
  projectsAddWorkItems,
  projectsApprove,
  projectsAssignLifecycle,
  projectsCancel,
  projectsChangeKey,
  projectsChangeProgram,
  projectsChangeProjectLifecycle,
  projectsComplete,
  projectsCreate,
  projectsDelete,
  projectsGetActivities,
  projectsGetMyProjectTasks,
  projectsGetMyProjectsSummary,
  projectsGetMyProjectsTaskMetrics,
  projectsGetProject,
  projectsGetProjectPlanSummary,
  projectsGetProjectPlanTree,
  projectsGetProjectStage,
  projectsGetProjectStatuses,
  projectsGetProjectTeam,
  projectsGetProjectWorkItems,
  projectsGetProjects,
  projectsGetProjectsPlanSummaries,
  projectsGetProjectsTaskMetrics,
  projectsGetStatusHistory,
  projectsPatchProjectStage,
  projectsRemoveWorkItems,
  projectsRevertStatus,
  projectsUpdate,
} from '@/src/services/api/projects'
import { apiSlice } from '../apiSlice'
import {
  CreateProjectRequest,
  JsonPatchOperation,
  ObjectIdAndKey,
  ProjectListDto,
  ProjectDetailsDto,
  UpdateProjectRequest,
  WorkItemListDto,
  ChangeProjectProgramRequest,
  ChangeProjectKeyRequest,
  AssignProjectLifecycleRequest,
  ProjectPlanNodeDto,
  ProjectStageDetailsDto,
  ProjectPlanSummaryDto,
  ProjectTeamMemberDto,
  MyProjectsSummaryDto,
  MyProjectTaskDto,
  ProjectsTaskMetricsDto,
  ProjectStatusHistoryDto,
  ProjectStatus,
  ProjectMemberRole,
  PagedResponseOfActivityLogDto,
} from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import { projectLinkTags } from '../work-management/workspace-api'
import { projectActivityTags } from './ppm-activity-tags'
import { MY_DELIVERABLES } from './project-deliverables-api'
import type { BaseOptionType } from 'antd/es/select'
import { StatusOptionModel } from '@/src/components/types'
import { chunk } from '@/src/utils'

/**
 * Project ids per plan-summaries request. The ids travel on the request line,
 * and a scope of a few hundred projects would push it past what a reverse
 * proxy accepts, so a large set goes as several requests merged into one
 * result.
 */
const PLAN_SUMMARIES_CHUNK_SIZE = 50

export interface GetProjectsRequest {
  status?: ProjectStatus[]
  portfolioId?: string
  role?: ProjectMemberRole[]
  /**
   * The employee the role filter applies to. Omitted, the server uses the
   * signed-in user's linked employee.
   */
  employeeId?: string
}

/**
 * The cache entries a stage edit has to refresh.
 *
 * A stage edit knows both ids, so it invalidates precisely: the plan tree by
 * whichever id its caller used, the single-project summary by key, and this
 * project's entry in the multi-project summary by guid. A type-only tag would
 * work too, but at the cost of refetching every project's summary.
 */
export const projectStageMutationTags = (
  projectId: string,
  projectKey: string,
) => [
  { type: QueryTags.ProjectPlanTree, id: projectKey },
  { type: QueryTags.ProjectPlanTree, id: projectId },
  { type: QueryTags.Project, id: 'MY_TASK_METRICS' },
  { type: QueryTags.Project, id: 'LIST' },
  { type: QueryTags.Project, id: projectId },
  { type: QueryTags.Project, id: projectKey },
  { type: QueryTags.Project, id: 'MY_SUMMARY' },
  { type: QueryTags.PortfolioProjects, id: 'LIST' },
  { type: QueryTags.ProgramProjects, id: 'LIST' },
]

/**
 * The caller's own project work on the home page — involvement counts, open
 * tasks and owned deliverables — which a project's status, key or existence
 * changes: tasks on a cancelled project leave the list, and links follow a new
 * key.
 */
export const myProjectWorkTags = [
  { type: QueryTags.Project, id: 'MY_SUMMARY' },
  { type: QueryTags.Project, id: 'MY_TASK_METRICS' },
  { type: QueryTags.ProjectDeliverable, id: MY_DELIVERABLES },
]

export const projectsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getProjects: builder.query<
      ProjectListDto[],
      GetProjectsRequest | undefined
    >({
      queryFn: (request = undefined) =>
        fromApi(() =>
          projectsGetProjects({
            status: request?.status,
            portfolioId: request?.portfolioId,
            role: request?.role,
            employeeId: request?.employeeId,
          }),
        ),
      providesTags: () => [{ type: QueryTags.Project, id: 'LIST' }],
    }),

    getProject: builder.query<ProjectDetailsDto, string>({
      queryFn: (idOrKey) => fromApi(() => projectsGetProject(idOrKey)),
      // Tag by both the resolved GUID id and the original arg (key). The detail page fetches by key,
      // while mutations such as recording a score invalidate by id — without the id tag those would
      // never refetch, leaving denormalized fields (e.g. currentScore) stale.
      providesTags: (result, error, arg) => [
        ...(result ? [{ type: QueryTags.Project, id: result.id }] : []),
        { type: QueryTags.Project, id: arg },
      ],
    }),

    createProject: builder.mutation<ObjectIdAndKey, CreateProjectRequest>({
      queryFn: (request) => fromApi(() => projectsCreate(request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.Project, id: 'LIST' },
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: 'LIST' },
      ]),
    }),

    updateProject: builder.mutation<
      void,
      { request: UpdateProjectRequest; cacheKey: string }
    >({
      queryFn: ({ request }) =>
        fromApi(() => projectsUpdate(request.id, request)),
      invalidatesTags: unlessRefused((result, { request, cacheKey }) => [
        { type: QueryTags.Project, id: 'LIST' },
        { type: QueryTags.Project, id: cacheKey },
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: 'LIST' },
        ...projectActivityTags(request.id),
      ]),
    }),

    changeProjectProgram: builder.mutation<
      void,
      { id: string; request: ChangeProjectProgramRequest; cacheKey: string }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => projectsChangeProgram(id, request)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.Project, id: 'LIST' },
        { type: QueryTags.Project, id: cacheKey },
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: 'LIST' },
        ...projectActivityTags(id),
      ]),
    }),

    changeProjectKey: builder.mutation<
      void,
      { id: string; request: ChangeProjectKeyRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => projectsChangeKey(id, request)),
      invalidatesTags: unlessRefused((_result, { id, request }) => [
        { type: QueryTags.Project, id: 'LIST' },
        // If any screens already cached the *new* key, ensure it's refreshed.
        { type: QueryTags.Project, id: request.key },
        ...projectActivityTags(id),
        ...myProjectWorkTags,
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: 'LIST' },
      ]),
    }),

    approveProject: builder.mutation<void, { id: string; cacheKey: string }>({
      queryFn: ({ id }) => fromApi(() => projectsApprove(id)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.Project, id: 'LIST' },
        { type: QueryTags.Project, id: cacheKey },
        { type: QueryTags.Project, id: `STATUS-HISTORY-${id}` },
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: 'LIST' },
        ...projectActivityTags(id),
        ...myProjectWorkTags,
      ]),
    }),

    activateProject: builder.mutation<void, { id: string; cacheKey: string }>({
      queryFn: ({ id }) => fromApi(() => projectsActivate(id)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.Project, id: 'LIST' },
        { type: QueryTags.Project, id: cacheKey },
        { type: QueryTags.Project, id: `STATUS-HISTORY-${id}` },
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: 'LIST' },
        ...projectActivityTags(id),
        ...myProjectWorkTags,
      ]),
    }),

    completeProject: builder.mutation<void, { id: string; cacheKey: string }>({
      queryFn: ({ id }) => fromApi(() => projectsComplete(id)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.Project, id: 'LIST' },
        { type: QueryTags.Project, id: cacheKey },
        { type: QueryTags.Project, id: `STATUS-HISTORY-${id}` },
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: 'LIST' },
        ...projectActivityTags(id),
        ...myProjectWorkTags,
      ]),
    }),

    cancelProject: builder.mutation<void, { id: string; cacheKey: string }>({
      queryFn: ({ id }) => fromApi(() => projectsCancel(id)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.Project, id: 'LIST' },
        { type: QueryTags.Project, id: cacheKey },
        { type: QueryTags.Project, id: `STATUS-HISTORY-${id}` },
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: 'LIST' },
        ...projectActivityTags(id),
        ...myProjectWorkTags,
      ]),
    }),

    revertProjectStatus: builder.mutation<
      void,
      { id: string; cacheKey: string; toStatus: ProjectStatus; reason: string }
    >({
      queryFn: ({ id, toStatus, reason }) =>
        fromApi(() =>
          projectsRevertStatus(id, {
            toStatus,
            reason,
          }),
        ),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.Project, id: 'LIST' },
        { type: QueryTags.Project, id: cacheKey },
        { type: QueryTags.Project, id: `STATUS-HISTORY-${id}` },
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: 'LIST' },
        ...projectActivityTags(id),
        ...myProjectWorkTags,
      ]),
    }),

    deleteProject: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => projectsDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.Project, id: 'LIST' },
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: 'LIST' },
        ...myProjectWorkTags,
      ]),
    }),

    getProjectWorkItems: builder.query<WorkItemListDto[], string>({
      queryFn: (id) => fromApi(() => projectsGetProjectWorkItems(id)),
      providesTags: (result, error, id) => [
        QueryTags.WorkItem,
        { type: QueryTags.ProjectWorkItems, id },
      ],
    }),

    addProjectWorkItems: builder.mutation<
      void,
      { projectId: string; workItemIds: string[] }
    >({
      queryFn: ({ projectId, workItemIds }) =>
        fromApi(() =>
          projectsAddWorkItems(projectId, {
            workItemIds,
          }),
        ),
      // A moved work item leaves another project's list too.
      invalidatesTags: unlessRefused(projectLinkTags),
    }),

    removeProjectWorkItems: builder.mutation<
      void,
      { projectId: string; workItemIds: string[] }
    >({
      queryFn: ({ projectId, workItemIds }) =>
        fromApi(() =>
          projectsRemoveWorkItems(projectId, {
            workItemIds,
          }),
        ),
      // The work items may fall back to their parent's project.
      invalidatesTags: unlessRefused(projectLinkTags),
    }),

    getProjectStatusOptions: builder.query<
      StatusOptionModel<ProjectStatus>[],
      void
    >({
      queryFn: () =>
        fromApi(async () => {
          const statuses = await projectsGetProjectStatuses()

          const data: StatusOptionModel<ProjectStatus>[] = statuses
            .sort((a, b) => a.order - b.order)
            .map((s) => ({
              value: s.code,
              label: s.name,
              lifecycleCategory: s.lifecycleCategory,
            }))
          return data
        }),
      providesTags: () => [QueryTags.ProjectStatusOptions],
    }),

    getProjectOptions: builder.query<BaseOptionType[], void>({
      queryFn: () =>
        fromApi(async () => {
          const portfolios = await projectsGetProjects()

          const data: BaseOptionType[] = portfolios
            .sort((a, b) => a.name.localeCompare(b.name))
            .map((category) => ({
              label: `${category.name} (${category.key})`,
              value: category.id,
            }))
          return data
        }),
    }),

    assignProjectLifecycle: builder.mutation<
      void,
      { id: string; request: AssignProjectLifecycleRequest; cacheKey: string }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => projectsAssignLifecycle(id, request)),
      invalidatesTags: unlessRefused((result, { id, cacheKey }) => [
        { type: QueryTags.Project, id: 'LIST' },
        { type: QueryTags.Project, id: cacheKey },
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: 'LIST' },
        ...projectActivityTags(id),
      ]),
    }),

    getProjectPlanTree: builder.query<ProjectPlanNodeDto[], string>({
      queryFn: (idOrKey) => fromApi(() => projectsGetProjectPlanTree(idOrKey)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.ProjectPlanTree, id: arg },
      ],
    }),

    getProjectStage: builder.query<
      ProjectStageDetailsDto,
      { projectId: string; stageId: string }
    >({
      queryFn: ({ projectId, stageId }) =>
        fromApi(() => projectsGetProjectStage(projectId, stageId)),
    }),

    patchProjectStage: builder.mutation<
      void,
      {
        projectId: string
        projectKey: string
        stageId: string
        patchOperations: JsonPatchOperation[]
      }
    >({
      queryFn: ({ projectId, stageId, patchOperations }) =>
        fromApi(() =>
          projectsPatchProjectStage(projectId, stageId, patchOperations),
        ),
      invalidatesTags: unlessRefused((result, { projectId, projectKey }) =>
        projectStageMutationTags(projectId, projectKey),
      ),
    }),

    changeProjectLifecycle: builder.mutation<
      void,
      {
        projectId: string
        request: {
          lifecycleId: string
          stageMapping: Record<string, string>
        }
      }
    >({
      queryFn: ({ projectId, request }) =>
        fromApi(() =>
          projectsChangeProjectLifecycle(projectId, request as any),
        ),
      invalidatesTags: unlessRefused((result, { projectId }) => [
        { type: QueryTags.Project },
        { type: QueryTags.ProjectPlanTree },
        ...projectActivityTags(projectId),
      ]),
    }),

    getProjectPlanSummary: builder.query<
      ProjectPlanSummaryDto,
      { projectKey: string; employeeId?: string }
    >({
      queryFn: ({ projectKey, employeeId }) =>
        fromApi(() =>
          projectsGetProjectPlanSummary(projectKey, {
            employeeId: employeeId,
          }),
        ),
      providesTags: (result, error, arg) => [
        { type: QueryTags.ProjectPlanTree, id: arg.projectKey },
      ],
    }),

    getProjectsPlanSummaries: builder.query<
      Record<string, ProjectPlanSummaryDto>,
      {
        projectIds: string[]
        role?: ProjectMemberRole[]
        employeeId?: string
        /** Count every task rather than the ones the employee can see. */
        allTasks?: boolean
      }
    >({
      queryFn: ({ projectIds, role, employeeId, allTasks }) =>
        fromApi(async () => {
          const pages = await Promise.all(
            chunk(projectIds, PLAN_SUMMARIES_CHUNK_SIZE).map((ids) =>
              projectsGetProjectsPlanSummaries({
                projectId: ids,
                role: role,
                employeeId: employeeId,
                allTasks: allTasks ?? false,
              }),
            ),
          )
          const data = Object.assign({}, ...pages) as Record<
            string,
            ProjectPlanSummaryDto
          >
          return data
        }),
      providesTags: (result, error, arg) => [
        ...arg.projectIds.map((id) => ({
          type: QueryTags.ProjectPlanTree as const,
          id,
        })),
      ],
    }),

    getMyProjectsSummary: builder.query<
      MyProjectsSummaryDto,
      { status?: ProjectStatus[] } | void
    >({
      queryFn: (request = undefined) =>
        fromApi(async () => {
          const status =
            request && 'status' in request ? request.status : undefined
          const data = await projectsGetMyProjectsSummary({ status: status })
          return data
        }),
      providesTags: () => [{ type: QueryTags.Project, id: 'MY_SUMMARY' }],
    }),

    getProjectsTaskMetrics: builder.query<
      ProjectsTaskMetricsDto,
      {
        status?: ProjectStatus[]
        role?: ProjectMemberRole[]
        employeeId?: string
      } | void
    >({
      queryFn: (request = undefined) =>
        fromApi(() =>
          projectsGetProjectsTaskMetrics({
            status: request?.status,
            role: request?.role,
            employeeId: request?.employeeId,
          }),
        ),
      // Shares the "my" tag: every mutation that moves a task already
      // invalidates it, and the metrics for another employee move on the
      // same edits.
      providesTags: () => [{ type: QueryTags.Project, id: 'MY_TASK_METRICS' }],
    }),

    getMyProjectsTaskMetrics: builder.query<
      ProjectsTaskMetricsDto,
      { status?: ProjectStatus[]; role?: ProjectMemberRole[] } | void
    >({
      queryFn: (request = undefined) =>
        fromApi(() =>
          projectsGetMyProjectsTaskMetrics({
            status: request?.status,
            role: request?.role,
          }),
        ),
      providesTags: () => [{ type: QueryTags.Project, id: 'MY_TASK_METRICS' }],
    }),

    getMyProjectTasks: builder.query<
      MyProjectTaskDto[],
      { status?: ProjectStatus[] } | void
    >({
      queryFn: (request = undefined) =>
        fromApi(() =>
          projectsGetMyProjectTasks({
            status: request?.status,
          }),
        ),
      // The metrics tag: every mutation that moves a task already invalidates it.
      providesTags: () => [{ type: QueryTags.Project, id: 'MY_TASK_METRICS' }],
    }),

    getProjectTeam: builder.query<ProjectTeamMemberDto[], string>({
      queryFn: (idOrKey) => fromApi(() => projectsGetProjectTeam(idOrKey)),
      providesTags: (_result, _error, idOrKey) => [
        { type: QueryTags.Project, id: `TEAM-${idOrKey}` },
      ],
    }),

    getProjectStatusHistory: builder.query<ProjectStatusHistoryDto[], string>({
      queryFn: (id) => fromApi(() => projectsGetStatusHistory(id)),
      providesTags: (_result, _error, id) => [
        { type: QueryTags.Project, id: `STATUS-HISTORY-${id}` },
      ],
    }),

    getProjectActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          projectsGetActivities(String(idOrKey), {
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),
  }),
})

export const {
  useGetProjectsQuery,
  useGetProjectQuery,
  useCreateProjectMutation,
  useUpdateProjectMutation,
  useChangeProjectProgramMutation,
  useChangeProjectKeyMutation,
  useApproveProjectMutation,
  useActivateProjectMutation,
  useCompleteProjectMutation,
  useCancelProjectMutation,
  useRevertProjectStatusMutation,
  useDeleteProjectMutation,
  useGetProjectWorkItemsQuery,
  useAddProjectWorkItemsMutation,
  useRemoveProjectWorkItemsMutation,
  useGetProjectOptionsQuery,
  useGetProjectStatusOptionsQuery,
  useAssignProjectLifecycleMutation,
  useGetProjectPlanTreeQuery,
  useGetProjectStageQuery,
  usePatchProjectStageMutation,
  useChangeProjectLifecycleMutation,
  useGetProjectPlanSummaryQuery,
  useGetProjectsPlanSummariesQuery,
  useGetMyProjectsSummaryQuery,
  useGetProjectsTaskMetricsQuery,
  useGetMyProjectsTaskMetricsQuery,
  useGetMyProjectTasksQuery,
  useGetProjectTeamQuery,
  useGetProjectStatusHistoryQuery,
  useGetProjectActivitiesQuery,
  useLazyGetProjectActivitiesQuery,
} = projectsApi
