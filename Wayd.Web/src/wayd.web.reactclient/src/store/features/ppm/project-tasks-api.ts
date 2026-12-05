import {
  projectTasksAddTaskDependency,
  projectTasksCreateProjectTask,
  projectTasksDeleteProjectTask,
  projectTasksGetCriticalPath,
  projectTasksGetProjectTask,
  projectTasksGetProjectTasks,
  projectTasksGetTaskPriorities,
  projectTasksGetTaskStatuses,
  projectTasksGetTaskTypes,
  projectTasksPatchProjectTask,
  projectTasksRemoveTaskDependency,
  projectTasksUpdateProjectTask,
  projectTasksUpdateProjectTaskPlacement,
} from '@/src/services/api/project-tasks'
import { projectsGetProjectPlanTree } from '@/src/services/api/projects'
import { apiSlice } from '../apiSlice'
import {
  JsonPatchOperation,
  ProjectTaskListDto,
  ProjectTaskDto,
  CreateProjectTaskRequest,
  UpdateProjectTaskRequest,
  AddTaskDependencyRequest,
  ProjectTaskIdAndKey,
  UpdateProjectTaskPlacementRequest,
  TaskStatus,
} from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import { OptionModel } from '@/src/components/types'

interface GetProjectTasksParams {
  projectIdOrKey: string
  status?: TaskStatus
  parentId?: string
}

/**
 * The cache entries a task mutation has to refresh.
 *
 * The plan summaries — the Schedule counts on the project page and the metric
 * cards on the dashboard — are separate queries from the plan tree, so a task's
 * dates or status changing has to invalidate them explicitly. Miss one and
 * nothing errors: the grid updates and the counts beside it silently disagree.
 *
 * Every call site passes a project KEY, while the multi-project summary
 * publishes a tag per project GUID — so that query is unreachable by id from
 * here, and the untyped ProjectPlanTree entry is the only thing that refreshes
 * the dashboard's per-project counts. Stage edits carry both ids and can
 * therefore invalidate precisely; these cannot.
 */
export const projectTaskMutationTags = (projectIdOrKey: string) => [
  { type: QueryTags.ProjectTask, id: `LIST-${projectIdOrKey}` },
  { type: QueryTags.ProjectTaskTree, id: `TREE-${projectIdOrKey}` },
  { type: QueryTags.ProjectPlanTree, id: projectIdOrKey },
  { type: QueryTags.ProjectPlanTree },
  { type: QueryTags.Project, id: 'MY_TASK_METRICS' },
  // A deliverable's progress is derived from its tasks, and deliverables are
  // tagged by project GUID, which a key cannot reach.
  { type: QueryTags.ProjectDeliverable },
]

export const projectTasksApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getProjectTasks: builder.query<ProjectTaskListDto[], GetProjectTasksParams>(
      {
        queryFn: ({ projectIdOrKey, status, parentId }) =>
          fromApi(() =>
            projectTasksGetProjectTasks(projectIdOrKey, {
              status: status,
              parentId: parentId,
            }),
          ),
        providesTags: (result, error, { projectIdOrKey }) => [
          { type: QueryTags.ProjectTask, id: `LIST-${projectIdOrKey}` },
        ],
      },
    ),

    getProjectTask: builder.query<
      ProjectTaskDto,
      { projectIdOrKey: string; taskIdOrKey: string }
    >({
      queryFn: ({ projectIdOrKey, taskIdOrKey }) =>
        fromApi(() => projectTasksGetProjectTask(projectIdOrKey, taskIdOrKey)),
      providesTags: (result, error, { taskIdOrKey }) => [
        { type: QueryTags.ProjectTask, id: taskIdOrKey },
      ],
    }),

    createProjectTask: builder.mutation<
      ProjectTaskIdAndKey,
      { projectIdOrKey: string; request: CreateProjectTaskRequest }
    >({
      queryFn: ({ projectIdOrKey, request }) =>
        fromApi(() => projectTasksCreateProjectTask(projectIdOrKey, request)),
      invalidatesTags: unlessRefused((result, { projectIdOrKey }) =>
        projectTaskMutationTags(projectIdOrKey),
      ),
    }),

    updateProjectTask: builder.mutation<
      void,
      {
        projectIdOrKey: string
        request: UpdateProjectTaskRequest
        cacheKey: string
      }
    >({
      queryFn: ({ projectIdOrKey, request }) =>
        fromApi(() =>
          projectTasksUpdateProjectTask(projectIdOrKey, request.id, request),
        ),
      invalidatesTags: unlessRefused((result, { projectIdOrKey, cacheKey }) => [
        ...projectTaskMutationTags(projectIdOrKey),
        { type: QueryTags.ProjectTask, id: cacheKey },
      ]),
    }),

    patchProjectTask: builder.mutation<
      void,
      {
        projectIdOrKey: string
        taskId: string
        patchOperations: JsonPatchOperation[]
        cacheKey: string
      }
    >({
      queryFn: ({ projectIdOrKey, taskId, patchOperations }) =>
        fromApi(() =>
          projectTasksPatchProjectTask(projectIdOrKey, taskId, patchOperations),
        ),
      invalidatesTags: unlessRefused(
        (_result, { projectIdOrKey, cacheKey }) => [
          ...projectTaskMutationTags(projectIdOrKey),
          { type: QueryTags.ProjectTask, id: cacheKey },
        ],
      ),
    }),

    deleteProjectTask: builder.mutation<
      void,
      { projectIdOrKey: string; id: string }
    >({
      queryFn: ({ projectIdOrKey, id }) =>
        fromApi(() => projectTasksDeleteProjectTask(projectIdOrKey, id)),
      invalidatesTags: unlessRefused((result, { projectIdOrKey }) =>
        projectTaskMutationTags(projectIdOrKey),
      ),
    }),

    updateProjectTaskPlacement: builder.mutation<
      void,
      {
        projectIdOrKey: string
        id: string
        request: UpdateProjectTaskPlacementRequest
      }
    >({
      queryFn: ({ projectIdOrKey, id, request }) =>
        fromApi(() =>
          projectTasksUpdateProjectTaskPlacement(projectIdOrKey, id, request),
        ),
      invalidatesTags: unlessRefused((result, { projectIdOrKey }) =>
        projectTaskMutationTags(projectIdOrKey),
      ),
    }),

    getCriticalPath: builder.query<string[], { projectIdOrKey: string }>({
      queryFn: ({ projectIdOrKey }) =>
        fromApi(() => projectTasksGetCriticalPath(projectIdOrKey)),
      providesTags: (result, error, { projectIdOrKey }) => [
        { type: QueryTags.ProjectCriticalPath, id: projectIdOrKey },
      ],
    }),

    addTaskDependency: builder.mutation<
      void,
      {
        projectIdOrKey: string
        id: string
        request: AddTaskDependencyRequest
      }
    >({
      queryFn: ({ projectIdOrKey, id, request }) =>
        fromApi(() =>
          projectTasksAddTaskDependency(projectIdOrKey, id, request),
        ),
      invalidatesTags: unlessRefused((result, { projectIdOrKey, request }) => [
        { type: QueryTags.ProjectTask, id: `LIST-${projectIdOrKey}` },
        { type: QueryTags.ProjectTask, id: request.predecessorId },
        { type: QueryTags.ProjectTask, id: request.successorId },
        { type: QueryTags.ProjectTaskDependency, id: projectIdOrKey },
        { type: QueryTags.ProjectCriticalPath, id: projectIdOrKey },
      ]),
    }),

    removeTaskDependency: builder.mutation<
      void,
      {
        projectIdOrKey: string
        id: string
        successorId: string
      }
    >({
      queryFn: ({ projectIdOrKey, id, successorId }) =>
        fromApi(() =>
          projectTasksRemoveTaskDependency(projectIdOrKey, id, successorId),
        ),
      invalidatesTags: unlessRefused(
        (result, { projectIdOrKey, id, successorId }) => [
          { type: QueryTags.ProjectTask, id: `LIST-${projectIdOrKey}` },
          { type: QueryTags.ProjectTask, id: id },
          { type: QueryTags.ProjectTask, id: successorId },
          { type: QueryTags.ProjectTaskDependency, id: projectIdOrKey },
          { type: QueryTags.ProjectCriticalPath, id: projectIdOrKey },
        ],
      ),
    }),

    getTaskStatusOptions: builder.query<
      OptionModel<number>[],
      { forMilestone?: boolean } | void
    >({
      queryFn: (arg) =>
        fromApi(async () => {
          const forMilestone =
            arg && typeof arg === 'object' ? arg.forMilestone : false
          const data = await projectTasksGetTaskStatuses()
          const options = data
            .sort((a, b) => a.order - b.order)
            .map((s) => ({
              value: s.id,
              label: s.name,
            }))

          // A milestone has no In Progress status.
          return forMilestone
            ? options.filter((opt) => opt.label !== 'In Progress')
            : options
        }),
      providesTags: (_result, _error, arg) => {
        const forMilestone =
          arg && typeof arg === 'object' ? arg.forMilestone : false
        return [
          {
            type: QueryTags.TaskStatusOptions,
            id: forMilestone ? 'MILESTONE' : 'LIST',
          },
        ]
      },
    }),

    getTaskPriorityOptions: builder.query<OptionModel<number>[], void>({
      queryFn: () =>
        fromApi(async () => {
          const data = await projectTasksGetTaskPriorities()
          return data
            .sort((a, b) => a.order - b.order)
            .map((p) => ({
              value: p.id,
              label: p.name,
            }))
        }),
      providesTags: () => [{ type: QueryTags.TaskPriorityOptions, id: 'LIST' }],
    }),

    getTaskTypeOptions: builder.query<OptionModel<number>[], void>({
      queryFn: () =>
        fromApi(async () => {
          const data = await projectTasksGetTaskTypes()
          return data
            .sort((a, b) => a.order - b.order)
            .map((t) => ({
              value: t.id,
              label: t.name,
            }))
        }),
      providesTags: () => [{ type: QueryTags.TaskTypeOptions, id: 'LIST' }],
    }),

    getParentTaskOptions: builder.query<
      Array<{
        value: string
        title: string
        selectable?: boolean
        children?: Array<{
          value: string
          title: string
          children?: any[]
        }>
      }>,
      { projectIdOrKey: string; excludeTaskId?: string }
    >({
      queryFn: ({ projectIdOrKey, excludeTaskId }) =>
        fromApi(async () => {
          const planData = await projectsGetProjectPlanTree(projectIdOrKey)

          // Convert task nodes to TreeSelect format, excluding milestones and a specific task
          const convertTasksToTreeSelect = (
            nodes: any[],
          ): Array<{
            value: string
            title: string
            children?: any[]
          }> => {
            return nodes
              .filter(
                (t: any) =>
                  t.id !== excludeTaskId &&
                  t.nodeType !== 'Stage' &&
                  t.type?.name !== 'Milestone',
              )
              .map((t: any) => ({
                value: t.id,
                title: `${t.key} - ${t.name}`,
                children:
                  t.children && t.children.length > 0
                    ? convertTasksToTreeSelect(t.children)
                    : undefined,
              }))
          }

          // Build tree with stages as top-level selectable parents
          const data = planData.map((node: any) => {
            if (node.nodeType === 'Stage') {
              return {
                value: node.id,
                title: node.name,
                children:
                  node.children && node.children.length > 0
                    ? convertTasksToTreeSelect(node.children)
                    : undefined,
              }
            }
            // Non-stage root nodes (shouldn't happen with lifecycle, but handle gracefully)
            return {
              value: node.id,
              title: `${node.key} - ${node.name}`,
              children:
                node.children && node.children.length > 0
                  ? convertTasksToTreeSelect(node.children)
                  : undefined,
            }
          })
          return data
        }),
      providesTags: (result, error, { projectIdOrKey }) => [
        { type: QueryTags.ProjectPlanTree, id: projectIdOrKey },
      ],
    }),
  }),
})

export const {
  useGetProjectTasksQuery,
  useGetProjectTaskQuery,
  useCreateProjectTaskMutation,
  useUpdateProjectTaskMutation,
  usePatchProjectTaskMutation,
  useDeleteProjectTaskMutation,
  useUpdateProjectTaskPlacementMutation,
  useGetCriticalPathQuery,
  useAddTaskDependencyMutation,
  useRemoveTaskDependencyMutation,
  useGetTaskStatusOptionsQuery,
  useGetTaskPriorityOptionsQuery,
  useGetTaskTypeOptionsQuery,
  useGetParentTaskOptionsQuery,
} = projectTasksApi
