import {
  AddWorkflowStatusRequest,
  CloneStatusWorkflowRequest,
  CreateStatusWorkflowRequest,
  DescribeWorkflowStatusRequest,
  ReassignWorkflowRequest,
  ReclassifyWorkflowStatusRequest,
  RenameWorkflowStatusRequest,
  ReorderWorkflowStatusesRequest,
  SetWorkflowTransitionModeRequest,
  SetWorkflowTransitionsRequest,
  StatusRemapPreviewDto,
  StatusWorkflowDetailsDto,
  StatusWorkflowListDto,
  StatusWorkflowState,
  UpdateStatusWorkflowRequest,
  WorkflowAssignmentDto,
  WorkflowOwnerTypeDto,
  PagedResponseOfActivityLogDto,
} from '@/src/services/api/wayd.schemas'
import {
  statusWorkflowsAddStatus,
  statusWorkflowsArchive,
  statusWorkflowsClone,
  statusWorkflowsCreate,
  statusWorkflowsDescribeStatus,
  statusWorkflowsGetActivities,
  statusWorkflowsGetOwnerTypes,
  statusWorkflowsGetStatusWorkflow,
  statusWorkflowsGetStatusWorkflows,
  statusWorkflowsPublish,
  statusWorkflowsReclassifyStatus,
  statusWorkflowsRemoveStatus,
  statusWorkflowsRenameStatus,
  statusWorkflowsReorderStatuses,
  statusWorkflowsSetTransitionMode,
  statusWorkflowsSetTransitions,
  statusWorkflowsUpdate,
} from '@/src/services/api/status-workflows'
import {
  workflowAssignmentsGetWorkflowAssignments,
  workflowAssignmentsPreviewRemap,
  workflowAssignmentsReassign,
} from '@/src/services/api/workflow-assignments'
import { apiSlice } from '../apiSlice'
import { fromApi, unlessRefused } from '../from-api'
import { QueryTags } from '../query-tags'

export const statusWorkflowsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getStatusWorkflows: builder.query<
      StatusWorkflowListDto[],
      { ownerType?: string; state?: StatusWorkflowState } | undefined
    >({
      queryFn: (args) =>
        fromApi(() =>
          statusWorkflowsGetStatusWorkflows({
            ownerType: args?.ownerType,
            state: args?.state,
          }),
        ),
      providesTags: () => [{ type: QueryTags.StatusWorkflow, id: 'LIST' }],
    }),

    getStatusWorkflow: builder.query<StatusWorkflowDetailsDto, string>({
      queryFn: (idOrKey) =>
        fromApi(() => statusWorkflowsGetStatusWorkflow(idOrKey)),
      // Tagged by both the resolved GUID id and the original arg (key). The page
      // fetches by key while every mutation invalidates by id — without the id
      // tag those would never refetch.
      providesTags: (result, error, arg) => [
        ...(result ? [{ type: QueryTags.StatusWorkflow, id: result.id }] : []),
        { type: QueryTags.StatusWorkflow, id: arg },
      ],
    }),

    getWorkflowOwnerTypes: builder.query<WorkflowOwnerTypeDto[], void>({
      queryFn: () => fromApi(() => statusWorkflowsGetOwnerTypes()),
    }),

    createStatusWorkflow: builder.mutation<string, CreateStatusWorkflowRequest>(
      {
        queryFn: (request) => fromApi(() => statusWorkflowsCreate(request)),
        invalidatesTags: unlessRefused([
          { type: QueryTags.StatusWorkflow, id: 'LIST' },
        ]),
      },
    ),

    updateStatusWorkflow: builder.mutation<
      void,
      { id: string; request: UpdateStatusWorkflowRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => statusWorkflowsUpdate(id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.StatusWorkflow, id: 'LIST' },
        { type: QueryTags.StatusWorkflow, id: arg.id },
        { type: QueryTags.ActivityLog, id: arg.id },
      ]),
    }),

    cloneStatusWorkflow: builder.mutation<
      string,
      { id: string; request: CloneStatusWorkflowRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => statusWorkflowsClone(id, request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.StatusWorkflow, id: 'LIST' },
      ]),
    }),

    publishStatusWorkflow: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => statusWorkflowsPublish(id)),
      invalidatesTags: unlessRefused((result, id) => [
        { type: QueryTags.StatusWorkflow, id: 'LIST' },
        { type: QueryTags.StatusWorkflow, id },
        { type: QueryTags.ActivityLog, id },
      ]),
    }),

    archiveStatusWorkflow: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => statusWorkflowsArchive(id)),
      invalidatesTags: unlessRefused((result, id) => [
        { type: QueryTags.StatusWorkflow, id: 'LIST' },
        { type: QueryTags.StatusWorkflow, id },
        { type: QueryTags.ActivityLog, id },
      ]),
    }),

    addWorkflowStatus: builder.mutation<
      string,
      { workflowId: string; request: AddWorkflowStatusRequest }
    >({
      queryFn: ({ workflowId, request }) =>
        fromApi(() => statusWorkflowsAddStatus(workflowId, request)),
      // Every workflow, not only this one: a status change alters the parent's publishability too.
      invalidatesTags: unlessRefused((result, { workflowId }) => [
        { type: QueryTags.StatusWorkflow },
        { type: QueryTags.ActivityLog, id: workflowId },
      ]),
    }),

    renameWorkflowStatus: builder.mutation<
      void,
      {
        workflowId: string
        statusId: string
        request: RenameWorkflowStatusRequest
      }
    >({
      queryFn: ({ workflowId, statusId, request }) =>
        fromApi(() =>
          statusWorkflowsRenameStatus(workflowId, statusId, request),
        ),
      invalidatesTags: unlessRefused((result, { workflowId }) => [
        { type: QueryTags.StatusWorkflow },
        { type: QueryTags.ActivityLog, id: workflowId },
      ]),
    }),

    describeWorkflowStatus: builder.mutation<
      void,
      {
        workflowId: string
        statusId: string
        request: DescribeWorkflowStatusRequest
      }
    >({
      queryFn: ({ workflowId, statusId, request }) =>
        fromApi(() =>
          statusWorkflowsDescribeStatus(workflowId, statusId, request),
        ),
      invalidatesTags: unlessRefused((result, { workflowId }) => [
        { type: QueryTags.StatusWorkflow },
        { type: QueryTags.ActivityLog, id: workflowId },
      ]),
    }),

    reclassifyWorkflowStatus: builder.mutation<
      void,
      {
        workflowId: string
        statusId: string
        request: ReclassifyWorkflowStatusRequest
      }
    >({
      queryFn: ({ workflowId, statusId, request }) =>
        fromApi(() =>
          statusWorkflowsReclassifyStatus(workflowId, statusId, request),
        ),
      invalidatesTags: unlessRefused((result, { workflowId }) => [
        { type: QueryTags.StatusWorkflow },
        { type: QueryTags.ActivityLog, id: workflowId },
      ]),
    }),

    removeWorkflowStatus: builder.mutation<
      void,
      { workflowId: string; statusId: string }
    >({
      queryFn: ({ workflowId, statusId }) =>
        fromApi(() => statusWorkflowsRemoveStatus(workflowId, statusId)),
      invalidatesTags: unlessRefused((result, { workflowId }) => [
        { type: QueryTags.StatusWorkflow },
        { type: QueryTags.ActivityLog, id: workflowId },
      ]),
    }),

    reorderWorkflowStatuses: builder.mutation<
      void,
      { workflowId: string; request: ReorderWorkflowStatusesRequest }
    >({
      queryFn: ({ workflowId, request }) =>
        fromApi(() => statusWorkflowsReorderStatuses(workflowId, request)),
      invalidatesTags: unlessRefused((result, { workflowId }) => [
        { type: QueryTags.StatusWorkflow },
        { type: QueryTags.ActivityLog, id: workflowId },
      ]),
    }),

    setWorkflowTransitionMode: builder.mutation<
      void,
      { workflowId: string; request: SetWorkflowTransitionModeRequest }
    >({
      queryFn: ({ workflowId, request }) =>
        fromApi(() => statusWorkflowsSetTransitionMode(workflowId, request)),
      invalidatesTags: unlessRefused((result, { workflowId }) => [
        { type: QueryTags.StatusWorkflow, id: workflowId },
        { type: QueryTags.ActivityLog, id: workflowId },
      ]),
    }),

    setWorkflowTransitions: builder.mutation<
      void,
      { workflowId: string; request: SetWorkflowTransitionsRequest }
    >({
      queryFn: ({ workflowId, request }) =>
        fromApi(() => statusWorkflowsSetTransitions(workflowId, request)),
      invalidatesTags: unlessRefused((result, { workflowId }) => [
        { type: QueryTags.StatusWorkflow, id: workflowId },
        { type: QueryTags.ActivityLog, id: workflowId },
      ]),
    }),

    getWorkflowAssignments: builder.query<
      WorkflowAssignmentDto[],
      string | undefined
    >({
      queryFn: (ownerType) =>
        fromApi(() =>
          workflowAssignmentsGetWorkflowAssignments({
            ownerType: ownerType,
          }),
        ),
      providesTags: () => [{ type: QueryTags.WorkflowAssignment, id: 'LIST' }],
    }),

    previewStatusRemap: builder.query<
      StatusRemapPreviewDto,
      { assignmentId: string; targetWorkflowId: string }
    >({
      queryFn: ({ assignmentId, targetWorkflowId }) =>
        fromApi(() =>
          workflowAssignmentsPreviewRemap(assignmentId, {
            targetWorkflowId: targetWorkflowId,
          }),
        ),
    }),

    reassignWorkflow: builder.mutation<
      number,
      { assignmentId: string; request: ReassignWorkflowRequest }
    >({
      queryFn: ({ assignmentId, request }) =>
        fromApi(() => workflowAssignmentsReassign(assignmentId, request)),
      // Every record of the owner type just changed status, so caches holding
      // those records are stale too — their histories, which gained the switch,
      // and the workflows they are drawn on, which carry the history tag. An
      // intake desk following the default names the workflow it follows.
      invalidatesTags: unlessRefused([
        { type: QueryTags.WorkflowAssignment, id: 'LIST' },
        { type: QueryTags.StatusWorkflow, id: 'LIST' },
        { type: QueryTags.Product },
        { type: QueryTags.StatusHistory },
        { type: QueryTags.IntakeDesk },
      ]),
    }),

    getStatusWorkflowActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          statusWorkflowsGetActivities(String(idOrKey), {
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
  useGetStatusWorkflowsQuery,
  useGetStatusWorkflowQuery,
  useGetWorkflowOwnerTypesQuery,
  useCreateStatusWorkflowMutation,
  useUpdateStatusWorkflowMutation,
  useCloneStatusWorkflowMutation,
  usePublishStatusWorkflowMutation,
  useArchiveStatusWorkflowMutation,
  useAddWorkflowStatusMutation,
  useRenameWorkflowStatusMutation,
  useDescribeWorkflowStatusMutation,
  useReclassifyWorkflowStatusMutation,
  useRemoveWorkflowStatusMutation,
  useReorderWorkflowStatusesMutation,
  useSetWorkflowTransitionModeMutation,
  useSetWorkflowTransitionsMutation,
  useGetWorkflowAssignmentsQuery,
  usePreviewStatusRemapQuery,
  useReassignWorkflowMutation,
  useGetStatusWorkflowActivitiesQuery,
  useLazyGetStatusWorkflowActivitiesQuery,
} = statusWorkflowsApi
