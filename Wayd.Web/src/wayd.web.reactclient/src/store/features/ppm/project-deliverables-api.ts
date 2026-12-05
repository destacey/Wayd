import {
  projectDeliverablesChangeStatus,
  projectDeliverablesCreateDeliverable,
  projectDeliverablesDeleteDeliverable,
  projectDeliverablesGetDeliverables,
  projectDeliverablesGetStatusHistory,
  projectDeliverablesGetStatusOptions,
  projectDeliverablesReorderDeliverables,
  projectDeliverablesSetDeliverableTasks,
  projectDeliverablesUpdateDeliverable,
} from '@/src/services/api/project-deliverables'
import { projectsGetMyProjectDeliverables } from '@/src/services/api/projects'
import {
  ChangeProjectDeliverableStatusRequest,
  CreateProjectDeliverableRequest,
  MyProjectDeliverableDto,
  ProjectDeliverableDto,
  StatusOptionDto,
  StatusTransitionDto,
  UpdateProjectDeliverableRequest,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import { projectActivityTags } from './ppm-activity-tags'

/** The tag id of the caller's own open deliverables, across projects. */
export const MY_DELIVERABLES = 'MY'

export interface ProjectDeliverableRef {
  projectId: string
  deliverableId: string
}

/**
 * Every deliverable change also moves the project's `revision`, which the
 * next change sends back as `expectedRevision`, so the project is refetched
 * along with its deliverables and its activity.
 */
const afterChange = (projectId: string) => [
  { type: QueryTags.ProjectDeliverable, id: projectId },
  // A change of owner, target date or status can move a deliverable on or off the caller's list.
  { type: QueryTags.ProjectDeliverable, id: MY_DELIVERABLES },
  { type: QueryTags.Project, id: projectId },
  ...projectActivityTags(projectId),
]

/**
 * Tasks carry the ids of the deliverables they serve, and the plan is fetched
 * by project key while deliverables are fetched by id, so a link change
 * refreshes every plan and task list rather than one it cannot name. Links do
 * not move the project's revision, so the project itself is left alone.
 */
const afterLinkChange = (projectId: string) => [
  { type: QueryTags.ProjectDeliverable, id: projectId },
  { type: QueryTags.ProjectPlanTree },
  { type: QueryTags.ProjectTask },
  { type: QueryTags.ProjectTaskTree },
]

export const projectDeliverablesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getMyProjectDeliverables: builder.query<MyProjectDeliverableDto[], void>({
      queryFn: () => fromApi(() => projectsGetMyProjectDeliverables()),
      providesTags: () => [
        { type: QueryTags.ProjectDeliverable, id: MY_DELIVERABLES },
      ],
    }),
    getProjectDeliverables: builder.query<ProjectDeliverableDto[], string>({
      queryFn: (projectId) =>
        fromApi(() => projectDeliverablesGetDeliverables(projectId)),
      providesTags: (_result, _error, projectId) => [
        { type: QueryTags.ProjectDeliverable, id: projectId },
      ],
    }),

    getProjectDeliverableStatusOptions: builder.query<
      StatusOptionDto[],
      ProjectDeliverableRef
    >({
      queryFn: ({ projectId, deliverableId }) =>
        fromApi(() =>
          projectDeliverablesGetStatusOptions(projectId, deliverableId),
        ),
      providesTags: (_result, _error, { projectId }) => [
        { type: QueryTags.ProjectDeliverable, id: projectId },
      ],
    }),

    getProjectDeliverableStatusHistory: builder.query<
      StatusTransitionDto[],
      ProjectDeliverableRef
    >({
      queryFn: ({ projectId, deliverableId }) =>
        fromApi(() =>
          projectDeliverablesGetStatusHistory(projectId, deliverableId),
        ),
      providesTags: (_result, _error, { projectId }) => [
        { type: QueryTags.ProjectDeliverable, id: projectId },
      ],
    }),

    createProjectDeliverable: builder.mutation<
      string,
      { projectId: string; request: CreateProjectDeliverableRequest }
    >({
      queryFn: ({ projectId, request }) =>
        fromApi(() => projectDeliverablesCreateDeliverable(projectId, request)),
      invalidatesTags: unlessRefused((_result, { projectId }) =>
        afterChange(projectId),
      ),
    }),

    updateProjectDeliverable: builder.mutation<
      null,
      ProjectDeliverableRef & { request: UpdateProjectDeliverableRequest }
    >({
      queryFn: ({ projectId, deliverableId, request }) =>
        fromApi(() =>
          projectDeliverablesUpdateDeliverable(
            projectId,
            deliverableId,
            request,
          ),
        ),
      invalidatesTags: unlessRefused((_result, { projectId }) =>
        afterChange(projectId),
      ),
    }),

    changeProjectDeliverableStatus: builder.mutation<
      null,
      ProjectDeliverableRef & {
        request: ChangeProjectDeliverableStatusRequest
      }
    >({
      queryFn: ({ projectId, deliverableId, request }) =>
        fromApi(() =>
          projectDeliverablesChangeStatus(projectId, deliverableId, request),
        ),
      invalidatesTags: unlessRefused((_result, { projectId }) =>
        afterChange(projectId),
      ),
    }),

    reorderProjectDeliverables: builder.mutation<
      null,
      { projectId: string; deliverableIds: string[]; expectedRevision: number }
    >({
      queryFn: ({ projectId, deliverableIds, expectedRevision }) =>
        fromApi(() =>
          projectDeliverablesReorderDeliverables(projectId, {
            deliverableIds,
            expectedRevision,
          }),
        ),
      invalidatesTags: unlessRefused((_result, { projectId }) =>
        afterChange(projectId),
      ),
    }),

    setProjectDeliverableTasks: builder.mutation<
      null,
      ProjectDeliverableRef & { taskIds: string[] }
    >({
      queryFn: ({ projectId, deliverableId, taskIds }) =>
        fromApi(() =>
          projectDeliverablesSetDeliverableTasks(projectId, deliverableId, {
            taskIds,
          }),
        ),
      invalidatesTags: unlessRefused((_result, { projectId }) =>
        afterLinkChange(projectId),
      ),
    }),

    deleteProjectDeliverable: builder.mutation<
      null,
      ProjectDeliverableRef & { expectedRevision: number }
    >({
      queryFn: ({ projectId, deliverableId, expectedRevision }) =>
        fromApi(() =>
          projectDeliverablesDeleteDeliverable(projectId, deliverableId, {
            expectedRevision: expectedRevision,
          }),
        ),
      // Deleting a deliverable unlinks the tasks that served it.
      invalidatesTags: unlessRefused((_result, { projectId }) => [
        ...afterChange(projectId),
        ...afterLinkChange(projectId),
      ]),
    }),
  }),
})

export const {
  useGetMyProjectDeliverablesQuery,
  useGetProjectDeliverablesQuery,
  useGetProjectDeliverableStatusOptionsQuery,
  useGetProjectDeliverableStatusHistoryQuery,
  useCreateProjectDeliverableMutation,
  useUpdateProjectDeliverableMutation,
  useChangeProjectDeliverableStatusMutation,
  useReorderProjectDeliverablesMutation,
  useSetProjectDeliverableTasksMutation,
  useDeleteProjectDeliverableMutation,
} = projectDeliverablesApi
