import { toInstant } from '@/src/utils/instant'
import {
  intakeChannelsArchive,
  intakeChannelsCreate,
  intakeChannelsGetIntakeChannels,
  intakeChannelsReorder,
  intakeChannelsRestore,
  intakeChannelsUpdate,
} from '@/src/services/api/intake-channels'
import {
  intakeDesksAddRequestsToPokerSession,
  intakeDesksChangeEstimationScale,
  intakeDesksChangeScoringModel,
  intakeDesksChangeWorkflow,
  intakeDesksCreate,
  intakeDesksDelete,
  intakeDesksGetEstimationScaleChoices,
  intakeDesksGetIntakeDesk,
  intakeDesksGetIntakeDesks,
  intakeDesksGetOpenEstimates,
  intakeDesksGetRoles,
  intakeDesksGetScoringModelChoices,
  intakeDesksGetVisibilities,
  intakeDesksGetWorkflow,
  intakeDesksGetWorkflowChoices,
  intakeDesksPreviewWorkflowChange,
  intakeDesksStartPokerSession,
  intakeDesksUpdate,
} from '@/src/services/api/intake-desks'
import { intakeEmployeeOptionsGetEmployeeOptions } from '@/src/services/api/intake-employee-options'
import {
  intakeRequestTagCategoriesAddTag,
  intakeRequestTagCategoriesCreate,
  intakeRequestTagCategoriesDelete,
  intakeRequestTagCategoriesDeleteTag,
  intakeRequestTagCategoriesGetIntakeRequestTagCategories,
  intakeRequestTagCategoriesReorder,
  intakeRequestTagCategoriesSetActive,
  intakeRequestTagCategoriesSetTagActive,
  intakeRequestTagCategoriesUpdate,
  intakeRequestTagCategoriesUpdateTag,
} from '@/src/services/api/intake-request-tag-categories'
import {
  intakeRequestTagsDeleteFreeTag,
  intakeRequestTagsMerge,
  intakeRequestTagsSearch,
  intakeRequestTagsUpdateFreeTag,
} from '@/src/services/api/intake-request-tags'
import {
  intakeRequestsAddOutcome,
  intakeRequestsAddParticipant,
  intakeRequestsChangeAssignee,
  intakeRequestsChangeEstimate,
  intakeRequestsChangeStatus,
  intakeRequestsCreate,
  intakeRequestsGetActivities,
  intakeRequestsGetArrivalStatuses,
  intakeRequestsGetIntakeRequest,
  intakeRequestsGetIntakeRequestEstimates,
  intakeRequestsGetIntakeRequestOutcomes,
  intakeRequestsGetIntakeRequestScores,
  intakeRequestsGetIntakeRequests,
  intakeRequestsGetNeedByBases,
  intakeRequestsGetNeedByBasisFamilies,
  intakeRequestsGetProjectDeliverables,
  intakeRequestsGetProjectIntakeRequests,
  intakeRequestsGetScoring,
  intakeRequestsGetStatusHistory,
  intakeRequestsGetStatusOptions,
  intakeRequestsGetStatusWorkflow,
  intakeRequestsGetWorkItemIntakeRequests,
  intakeRequestsPreviewScore,
  intakeRequestsRemoveOutcome,
  intakeRequestsRemoveParticipant,
  intakeRequestsReroute,
  intakeRequestsScore,
  intakeRequestsSetOutcomeDeliverables,
  intakeRequestsTag,
  intakeRequestsTagByName,
  intakeRequestsUntag,
  intakeRequestsUpdate,
  intakeRequestsWithdraw,
} from '@/src/services/api/intake-requests'
import {
  discussionTag,
  DiscussionChannelTypes,
} from '../common/discussions-api'
import {
  IntakeRequestsGetIntakeRequestsParams,
  AddIntakeRequestOutcomeRequest,
  AddIntakeRequestTagRequest,
  IntakeRequestProjectDeliverableDto,
  ProjectIntakeRequestDto,
  WorkItemIntakeRequestDto,
  ChangeIntakeRequestStatusRequest,
  CreateIntakeRequestTagCategoryRequest,
  IntakeRequestTagCategoryDto,
  IntakeRequestTagListItemDto,
  UpdateFreeIntakeRequestTagRequest,
  ReorderIntakeRequestTagCategoriesRequest,
  UpdateIntakeRequestTagCategoryRequest,
  UpdateIntakeRequestTagRequest,
  CreateIntakeChannelRequest,
  CreateIntakeDeskRequest,
  CreateIntakeRequestRequest,
  IntakeDeskWorkflowDto,
  IntakeRequestCurrentEstimateDto,
  IntakeRequestOutcomesDto,
  IntakeRequestCurrentScoreDto,
  IntakeDeskOpenEstimateCountDto,
  IntakeEstimationScaleChoiceDto,
  IntakeRequestScoringDto,
  IntakeScoringModelChoiceDto,
  ScoreIntakeRequestRequest,
  ScoringModelEvaluationDto,
  IntakeRequestArrivalStatusesDto,
  IntakeRequestStatusOptionDto,
  IntakeWorkflowChoiceDto,
  ScopedWorkflowChangePreviewDto,
  StatusRemapDecisionRequest,
  StatusTransitionDto,
  StatusWorkflowDetailsDto,
  WithdrawIntakeRequestRequest,
  EmployeeNavigationDto,
  IntakeChannelDto,
  IntakeDeskDto,
  IntakeDeskRoleDto,
  IntakeDeskVisibilityDto,
  IntakeRequestDetailsDto,
  IntakeRequestSummaryDto,
  NeedByBasisDto,
  NeedByBasisFamilyDto,
  ObjectIdAndKey,
  PagedResponseOfActivityLogDto,
  ReorderIntakeChannelsRequest,
  RerouteIntakeRequestRequest,
  UpdateIntakeChannelRequest,
  UpdateIntakeDeskRequest,
  UpdateIntakeRequestRequest,
  ScaleChangeEstimateHandling,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import { ActivityLogQueryArg } from '@/src/components/common/activities'

export interface IntakeRequestListArgs {
  deskId?: string
  /** Only requests the caller requested or submitted. */
  mine?: boolean
  /** Only requests still open: in the Proposed or Active status category. */
  openOnly?: boolean
  /** Only requests assigned to the caller. */
  assignedToMe?: boolean
  /** Only requests the caller was added to as a participant. */
  participating?: boolean
  /**
   * Closed requests only when they closed at or after this instant, as an ISO
   * string so the cache key stays serializable; open requests are unaffected.
   */
  closedSince?: string
}

/** The list's filters as the endpoints' query parameters. */
const listFilters = (
  args: IntakeRequestListArgs | void,
): IntakeRequestsGetIntakeRequestsParams => ({
  deskId: args?.deskId,
  mine: args?.mine,
  openOnly: args?.openOnly,
  assignedToMe: args?.assignedToMe,
  participating: args?.participating,
  closedSince: args?.closedSince
    ? toInstant(new Date(args.closedSince))
    : undefined,
})

export interface IntakeRequestParticipantArgs {
  requestId: string
  employeeId: string
}

export interface AddIntakeRequestOutcomeArgs {
  requestId: string
  request: AddIntakeRequestOutcomeRequest
}

export interface RemoveIntakeRequestOutcomeArgs {
  requestId: string
  /** The project or work item the outcome points at. */
  targetId: string
}

export interface SetIntakeRequestOutcomeDeliverablesArgs {
  requestId: string
  /** The project the outcome points at. */
  targetId: string
  /** The outcome's whole mapping after the change; an empty list clears it. */
  deliverableIds: string[]
  /** The mapping the change was made against; a different current one refuses it with 409. */
  expectedDeliverableIds: string[]
}

export interface GetIntakeRequestProjectDeliverablesArgs {
  requestId: string
  projectId: string
}

/** A project's list of the requests it came from or absorbed. */
const projectRequestsTag = (projectId: string) =>
  ({ type: QueryTags.IntakeRequest, id: `PROJECT-${projectId}` }) as const

/** A work item's list of the requests it delivers. */
const workItemRequestsTag = (workItemId: string) =>
  ({ type: QueryTags.IntakeRequest, id: `WORK-ITEM-${workItemId}` }) as const

/** The list on the outcome target's page, whichever kind of record the target is. */
const outcomeTargetTags = (targetId: string | undefined | null) =>
  targetId ? [projectRequestsTag(targetId), workItemRequestsTag(targetId)] : []

/**
 * A request's details are fetched by the key in the URL, and its mutations know only its id, so every
 * entry carries both tags. The activity log is keyed by id, which is what the request page passes.
 */
const requestTags = (requestId: string) => [
  { type: QueryTags.IntakeRequest, id: requestId },
  { type: QueryTags.ActivityLog, id: requestId },
  // The request's conversation shows its changes between the messages.
  discussionTag({
    channelType: DiscussionChannelTypes.IntakeRequest,
    ownerId: requestId,
  }),
]

/**
 * What a status move changes: the request, its activity and status history, every list it appears in, and
 * the waiting counts on its desk.
 */
const statusMoveTags = (requestId: string) => [
  ...requestTags(requestId),
  { type: QueryTags.StatusHistory, id: requestId },
  listTag,
  QueryTags.IntakeDesk,
  // A move in or out of an open status, or to another desk, changes which requests rank together.
  QueryTags.IntakeRequestScore,
]

const listTag = { type: QueryTags.IntakeRequest, id: 'LIST' } as const

/**
 * Every request's Activity and conversation, for a change that records an entry on many requests without naming
 * them: a desk change that unassigns or re-statuses its requests, a tag merged or deleted across desks.
 */
const everyRequestHistoryTags = [QueryTags.ActivityLog, QueryTags.Discussion]

/** Every outcomes read beside the list: a request's first outcome is not yet among the ids it provides. */
const outcomesListTag = {
  type: QueryTags.IntakeRequest,
  id: 'OUTCOMES',
} as const

const deskListTag = { type: QueryTags.IntakeDesk, id: 'LIST' } as const

const channelListTag = { type: QueryTags.IntakeChannel, id: 'LIST' } as const

const tagCategoryListTag = {
  type: QueryTags.IntakeRequestTagCategory,
  id: 'LIST',
} as const

export interface IntakeRequestTagArgs {
  requestId: string
  tagId: string
}

export interface TagIntakeRequestByNameArgs {
  requestId: string
  /** The typed name; the server applies the matching tag or a free tag of that name. */
  name: string
}

export interface SearchIntakeRequestTagsArgs {
  search?: string
  /** True for free tags only, false for tags in categories only, omitted for both. */
  isFree?: boolean
  includeInactive?: boolean
}

export interface MergeIntakeRequestTagArgs {
  /** The free tag to merge away. */
  id: string
  /** The tag its requests move to. */
  targetTagId: string
}

export interface IntakeRequestTagCategoryTagArgs {
  categoryId: string
  tagId: string
}

export interface ChangeIntakeRequestAssigneeArgs {
  requestId: string
  /** The desk member to assign, or undefined to unassign. */
  assigneeId?: string
}

export interface RerouteIntakeRequestArgs extends RerouteIntakeRequestRequest {
  requestId: string
}

export interface ChangeIntakeRequestStatusArgs extends ChangeIntakeRequestStatusRequest {
  requestId: string
}

export interface WithdrawIntakeRequestArgs extends WithdrawIntakeRequestRequest {
  requestId: string
}

export interface ScoreIntakeRequestArgs extends ScoreIntakeRequestRequest {
  requestId: string
}

export interface ChangeIntakeDeskScoringModelArgs {
  deskId: string
  /** An active model, or undefined to stop scoring the desk's requests. */
  scoringModelId?: string
}

export interface ChangeIntakeDeskEstimationScaleArgs {
  deskId: string
  /** An active scale, or undefined to stop estimating the desk's requests. */
  estimationScaleId?: string
  /** Whether the desk's open requests keep their estimates or have them cleared. */
  openEstimates: ScaleChangeEstimateHandling
}

export interface ChangeIntakeRequestEstimateArgs {
  requestId: string
  /** An estimate value of the desk's scale version, or undefined to clear the estimate. */
  value?: string
}

export const demandManagementApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getIntakeRequests: builder.query<
      IntakeRequestSummaryDto[],
      IntakeRequestListArgs | void
    >({
      queryFn: (args) =>
        fromApi(() => intakeRequestsGetIntakeRequests(listFilters(args))),
      providesTags: (result = []) => [
        listTag,
        ...result.map(({ id }) => ({ type: QueryTags.IntakeRequest, id })),
      ],
    }),

    // Answered beside the list rather than on it, since a score is substance and a summary is not.
    getIntakeRequestScores: builder.query<
      IntakeRequestCurrentScoreDto[],
      IntakeRequestListArgs | void
    >({
      queryFn: (args) =>
        fromApi(() => intakeRequestsGetIntakeRequestScores(listFilters(args))),
      providesTags: [{ type: QueryTags.IntakeRequestScore, id: 'LIST' }],
    }),

    // Answered beside the list for the same reason as the scores. It also carries the list's tag: a move,
    // a reroute or an import changes which requests hold an estimate as surely as estimating does.
    getIntakeRequestEstimates: builder.query<
      IntakeRequestCurrentEstimateDto[],
      IntakeRequestListArgs | void
    >({
      queryFn: (args) =>
        fromApi(() =>
          intakeRequestsGetIntakeRequestEstimates(listFilters(args)),
        ),
      providesTags: [
        { type: QueryTags.IntakeRequestEstimate, id: 'LIST' },
        listTag,
      ],
    }),

    // Answered beside the list, so a list can show what each request became without reading every request.
    getIntakeRequestOutcomes: builder.query<
      IntakeRequestOutcomesDto[],
      IntakeRequestListArgs | void
    >({
      queryFn: (args) =>
        fromApi(() =>
          intakeRequestsGetIntakeRequestOutcomes(listFilters(args)),
        ),
      providesTags: (result = []) => [
        listTag,
        outcomesListTag,
        ...result.map(({ requestId }) => ({
          type: QueryTags.IntakeRequest,
          id: requestId,
        })),
      ],
    }),

    /** Starts a poker session hosted by the desk, with a round per request. */
    startIntakeDeskPokerSession: builder.mutation<
      ObjectIdAndKey,
      {
        deskId: string
        name: string
        requestIds: string[]
        invitedEmployeeIds?: string[]
      }
    >({
      queryFn: ({ deskId, ...request }) =>
        fromApi(() => intakeDesksStartPokerSession(deskId, request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.PokerSession, id: 'LIST' },
      ]),
    }),

    /** Adds a round per request to a poker session the desk hosts. */
    addIntakeRequestsToPokerSession: builder.mutation<
      void,
      { deskId: string; sessionId: string; requestIds: string[] }
    >({
      queryFn: ({ deskId, sessionId, requestIds }) =>
        fromApi(() =>
          intakeDesksAddRequestsToPokerSession(deskId, sessionId, {
            requestIds,
          }),
        ),
      invalidatesTags: unlessRefused([
        { type: QueryTags.PokerSession, id: 'LIST' },
        QueryTags.PokerSessionRound,
      ]),
    }),

    changeIntakeRequestEstimate: builder.mutation<
      void,
      ChangeIntakeRequestEstimateArgs
    >({
      queryFn: ({ requestId, value }) =>
        fromApi(() => intakeRequestsChangeEstimate(requestId, { value })),
      // The desk's unestimated count changes with it.
      invalidatesTags: unlessRefused((_result, { requestId }) => [
        ...requestTags(requestId),
        QueryTags.IntakeRequestEstimate,
        QueryTags.IntakeDesk,
      ]),
    }),

    getIntakeRequestScoring: builder.query<IntakeRequestScoringDto, string>({
      queryFn: (requestId) =>
        fromApi(() => intakeRequestsGetScoring(requestId)),
      providesTags: (_result, _error, requestId) => [
        { type: QueryTags.IntakeRequestScore, id: requestId },
      ],
    }),

    // A new score moves the request among the others on its desk, so every request's rank is stale.
    scoreIntakeRequest: builder.mutation<string, ScoreIntakeRequestArgs>({
      queryFn: ({ requestId, ...request }) =>
        fromApi(() => intakeRequestsScore(requestId, request)),
      // The desk's unscored count changes with it, and the score is an entry in the request's Activity and conversation.
      invalidatesTags: unlessRefused((_result, { requestId }) => [
        ...requestTags(requestId),
        QueryTags.IntakeRequestScore,
        QueryTags.IntakeDesk,
      ]),
    }),

    // A mutation only because the ratings travel in a body: it records nothing, so it invalidates nothing.
    previewIntakeRequestScore: builder.mutation<
      ScoringModelEvaluationDto,
      ScoreIntakeRequestArgs
    >({
      queryFn: ({ requestId, ...request }) =>
        fromApi(() => intakeRequestsPreviewScore(requestId, request)),
    }),

    getIntakeRequest: builder.query<IntakeRequestDetailsDto, string>({
      queryFn: (idOrKey) =>
        fromApi(() => intakeRequestsGetIntakeRequest(idOrKey)),
      providesTags: (result, _error, idOrKey) => [
        ...(result
          ? [{ type: QueryTags.IntakeRequest, id: result.summary.id }]
          : []),
        { type: QueryTags.IntakeRequest, id: idOrKey },
      ],
    }),

    // Takes the shared activity-log argument so the request page can drive it with useActivityLog. The
    // request page passes the id, which is what mutations invalidate by.
    getIntakeRequestActivities: builder.query<
      PagedResponseOfActivityLogDto,
      ActivityLogQueryArg
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          intakeRequestsGetActivities(String(idOrKey), {
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: (_result, _error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),

    createIntakeRequest: builder.mutation<
      ObjectIdAndKey,
      CreateIntakeRequestRequest
    >({
      queryFn: (request) => fromApi(() => intakeRequestsCreate(request)),
      // A new request changes its desk's waiting count and whether the desk can be deleted.
      invalidatesTags: unlessRefused([listTag, QueryTags.IntakeDesk]),
    }),

    updateIntakeRequest: builder.mutation<void, UpdateIntakeRequestRequest>({
      queryFn: (request) =>
        fromApi(() => intakeRequestsUpdate(request.id, request)),
      invalidatesTags: unlessRefused((_result, { id }) => [
        ...requestTags(id),
        listTag,
      ]),
    }),

    addIntakeRequestParticipant: builder.mutation<
      void,
      IntakeRequestParticipantArgs
    >({
      queryFn: ({ requestId, employeeId }) =>
        fromApi(() =>
          intakeRequestsAddParticipant(requestId, {
            employeeId,
          }),
        ),
      // A request the new participant was not in is not among the ids a Participating list provides.
      invalidatesTags: unlessRefused((_result, { requestId }) => [
        ...requestTags(requestId),
        listTag,
      ]),
    }),

    // The assignee shows in every list the request appears in, so lists refetch too.
    changeIntakeRequestAssignee: builder.mutation<
      void,
      ChangeIntakeRequestAssigneeArgs
    >({
      queryFn: ({ requestId, assigneeId }) =>
        fromApi(() =>
          intakeRequestsChangeAssignee(requestId, {
            assigneeId,
          }),
        ),
      // The desk's unassigned count changes with it.
      invalidatesTags: unlessRefused((_result, { requestId }) => [
        ...requestTags(requestId),
        listTag,
        QueryTags.IntakeDesk,
      ]),
    }),

    // A move changes the desk on the request and the waiting counts on both desks.
    rerouteIntakeRequest: builder.mutation<void, RerouteIntakeRequestArgs>({
      queryFn: ({ requestId, ...request }) =>
        fromApi(() => intakeRequestsReroute(requestId, request)),
      // A move can change the request's status too.
      invalidatesTags: unlessRefused((_result, { requestId }) =>
        statusMoveTags(requestId),
      ),
    }),

    // The statuses the request can arrive in on a desk, which depend on the status it holds.
    getIntakeRequestArrivalStatuses: builder.query<
      IntakeRequestArrivalStatusesDto,
      { requestId: string; deskId: string }
    >({
      queryFn: ({ requestId, deskId }) =>
        fromApi(() =>
          intakeRequestsGetArrivalStatuses(requestId, {
            deskId: deskId,
          }),
        ),
      // Tagged with the destination desk too: its workflow decides the statuses.
      providesTags: (_result, _error, { requestId, deskId }) => [
        { type: QueryTags.IntakeRequest, id: requestId },
        { type: QueryTags.IntakeDesk, id: deskId },
      ],
    }),

    // Fetched by id: the options depend on the status the request holds, which a move invalidates by id.
    getIntakeRequestStatusOptions: builder.query<
      IntakeRequestStatusOptionDto[],
      string
    >({
      queryFn: (requestId) =>
        fromApi(() => intakeRequestsGetStatusOptions(requestId)),
      providesTags: (_result, _error, requestId) => [
        { type: QueryTags.IntakeRequest, id: requestId },
      ],
    }),

    changeIntakeRequestStatus: builder.mutation<
      void,
      ChangeIntakeRequestStatusArgs
    >({
      queryFn: ({ requestId, ...request }) =>
        fromApi(() => intakeRequestsChangeStatus(requestId, request)),
      invalidatesTags: unlessRefused((_result, { requestId }) =>
        statusMoveTags(requestId),
      ),
    }),

    withdrawIntakeRequest: builder.mutation<void, WithdrawIntakeRequestArgs>({
      queryFn: ({ requestId, ...request }) =>
        fromApi(() => intakeRequestsWithdraw(requestId, request)),
      invalidatesTags: unlessRefused((_result, { requestId }) =>
        statusMoveTags(requestId),
      ),
    }),

    /**
     * Fetched by id, the tag every status move invalidates, so the history never shows what it was before
     * the change.
     */
    getIntakeRequestStatusHistory: builder.query<StatusTransitionDto[], string>(
      {
        queryFn: (requestId) =>
          fromApi(() => intakeRequestsGetStatusHistory(requestId)),
        providesTags: (_result, _error, requestId) => [
          { type: QueryTags.StatusHistory, id: requestId },
        ],
      },
    ),

    // Tagged with the history too: a move to a desk on another workflow switches the request onto it.
    getIntakeRequestStatusWorkflow: builder.query<
      StatusWorkflowDetailsDto,
      string
    >({
      queryFn: (requestId) =>
        fromApi(() => intakeRequestsGetStatusWorkflow(requestId)),
      providesTags: (result, _error, requestId) => [
        ...(result ? [{ type: QueryTags.StatusWorkflow, id: result.id }] : []),
        { type: QueryTags.StatusHistory, id: requestId },
      ],
    }),

    removeIntakeRequestParticipant: builder.mutation<
      void,
      IntakeRequestParticipantArgs
    >({
      queryFn: ({ requestId, employeeId }) =>
        fromApi(() => intakeRequestsRemoveParticipant(requestId, employeeId)),
      invalidatesTags: unlessRefused((_result, { requestId }) =>
        requestTags(requestId),
      ),
    }),

    // Outcomes change whether finishing the request needs a reason; the request's tag refetches its status
    // options too.
    addIntakeRequestOutcome: builder.mutation<
      void,
      AddIntakeRequestOutcomeArgs
    >({
      queryFn: ({ requestId, request }) =>
        fromApi(() => intakeRequestsAddOutcome(requestId, request)),
      invalidatesTags: unlessRefused((_result, { requestId, request }) => [
        ...requestTags(requestId),
        ...outcomeTargetTags(request.projectId ?? request.workItemId),
        outcomesListTag,
      ]),
    }),

    removeIntakeRequestOutcome: builder.mutation<
      void,
      RemoveIntakeRequestOutcomeArgs
    >({
      queryFn: ({ requestId, targetId }) =>
        fromApi(() => intakeRequestsRemoveOutcome(requestId, targetId)),
      invalidatesTags: unlessRefused((_result, { requestId, targetId }) => [
        ...requestTags(requestId),
        ...outcomeTargetTags(targetId),
      ]),
    }),

    // The project's list names the deliverables each request waits on, and is keyed by the project's id, which
    // the outcome's target is.
    setIntakeRequestOutcomeDeliverables: builder.mutation<
      void,
      SetIntakeRequestOutcomeDeliverablesArgs
    >({
      queryFn: ({
        requestId,
        targetId,
        deliverableIds,
        expectedDeliverableIds,
      }) =>
        fromApi(() =>
          intakeRequestsSetOutcomeDeliverables(requestId, targetId, {
            deliverableIds,
            expectedDeliverableIds,
          }),
        ),
      invalidatesTags: unlessRefused((_result, { requestId, targetId }) => [
        ...requestTags(requestId),
        projectRequestsTag(targetId),
      ]),
    }),

    // Read from Demand Management's copy, which follows PPM in the background, so it is never cached for long.
    getIntakeRequestProjectDeliverables: builder.query<
      IntakeRequestProjectDeliverableDto[],
      GetIntakeRequestProjectDeliverablesArgs
    >({
      queryFn: ({ requestId, projectId }) =>
        fromApi(() =>
          intakeRequestsGetProjectDeliverables(requestId, projectId),
        ),
      keepUnusedDataFor: 0,
    }),

    getProjectIntakeRequests: builder.query<ProjectIntakeRequestDto[], string>({
      queryFn: (projectId) =>
        fromApi(() => intakeRequestsGetProjectIntakeRequests(projectId)),
      // Tagged with each request too, so a status change or rename on one refreshes the project's list.
      providesTags: (result = [], _error, projectId) => [
        projectRequestsTag(projectId),
        ...result.map(({ request }) => ({
          type: QueryTags.IntakeRequest,
          id: request.id,
        })),
      ],
    }),

    getWorkItemIntakeRequests: builder.query<
      WorkItemIntakeRequestDto[],
      string
    >({
      queryFn: (workItemId) =>
        fromApi(() => intakeRequestsGetWorkItemIntakeRequests(workItemId)),
      // Tagged with each request too, so a status change or rename on one refreshes the work item's list.
      providesTags: (result = [], _error, workItemId) => [
        workItemRequestsTag(workItemId),
        ...result.map(({ request }) => ({
          type: QueryTags.IntakeRequest,
          id: request.id,
        })),
      ],
    }),

    getNeedByBases: builder.query<NeedByBasisDto[], void>({
      queryFn: () => fromApi(() => intakeRequestsGetNeedByBases()),
      providesTags: [{ type: QueryTags.IntakeLookup, id: 'NEED-BY-BASES' }],
    }),

    getNeedByBasisFamilies: builder.query<NeedByBasisFamilyDto[], void>({
      queryFn: () => fromApi(() => intakeRequestsGetNeedByBasisFamilies()),
      providesTags: [{ type: QueryTags.IntakeLookup, id: 'NEED-BY-FAMILIES' }],
    }),

    getIntakeDesks: builder.query<
      IntakeDeskDto[],
      { submittableOnly?: boolean } | void
    >({
      queryFn: (args) =>
        fromApi(() =>
          intakeDesksGetIntakeDesks({
            submittableOnly: args?.submittableOnly,
          }),
        ),
      providesTags: (result = []) => [
        deskListTag,
        ...result.map(({ id }) => ({ type: QueryTags.IntakeDesk, id })),
      ],
    }),

    // Fetched by the key in the URL; mutations know only the id, so the entry carries both tags.
    getIntakeDesk: builder.query<IntakeDeskDto, string>({
      queryFn: (idOrKey) => fromApi(() => intakeDesksGetIntakeDesk(idOrKey)),
      providesTags: (result, _error, idOrKey) => [
        ...(result ? [{ type: QueryTags.IntakeDesk, id: result.id }] : []),
        { type: QueryTags.IntakeDesk, id: idOrKey },
      ],
    }),

    updateIntakeDesk: builder.mutation<void, UpdateIntakeDeskRequest>({
      queryFn: (request) =>
        fromApi(() => intakeDesksUpdate(request.id, request)),
      // Removing a member unassigns them from the desk's requests, recording it on each, and a rename shows on
      // every request on the desk, so every cached request refreshes too. The channels and tag categories it offers
      // may have changed.
      invalidatesTags: unlessRefused((_result, { id }) => [
        { type: QueryTags.IntakeDesk, id },
        deskListTag,
        QueryTags.IntakeRequest,
        // Members and visibility decide whose scores a reader may read, and so which ones rank.
        QueryTags.IntakeRequestScore,
        channelListTag,
        tagCategoryListTag,
        ...everyRequestHistoryTags,
      ]),
    }),

    deleteIntakeDesk: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => intakeDesksDelete(id)),
      invalidatesTags: unlessRefused([deskListTag]),
    }),

    // The workflow of each desk, for the Requests board, which draws one only when they agree. Tagged by
    // workflow rather than by desk: its columns change when a workflow is edited or a desk is pointed at
    // another, never when a request moves, and status moves invalidate every desk.
    getIntakeDeskWorkflows: builder.query<IntakeDeskWorkflowDto[], string[]>({
      queryFn: (deskIds) =>
        fromApi(() =>
          Promise.all(deskIds.map((id) => intakeDesksGetWorkflow(id))),
        ),
      providesTags: (result = []) => [
        { type: QueryTags.StatusWorkflow, id: 'LIST' },
        { type: QueryTags.WorkflowAssignment, id: 'LIST' },
        ...result.map((w) => ({
          type: QueryTags.StatusWorkflow,
          id: w.workflow.id,
        })),
      ],
    }),

    // Fetched by id, which the change invalidates; tagged with the workflow too, whose statuses it lists.
    getIntakeDeskWorkflow: builder.query<IntakeDeskWorkflowDto, string>({
      queryFn: (deskId) => fromApi(() => intakeDesksGetWorkflow(deskId)),
      providesTags: (result, _error, deskId) => [
        { type: QueryTags.IntakeDesk, id: deskId },
        ...(result
          ? [{ type: QueryTags.StatusWorkflow, id: result.workflow.id }]
          : []),
      ],
    }),

    getIntakeWorkflowChoices: builder.query<IntakeWorkflowChoiceDto[], void>({
      queryFn: () => fromApi(() => intakeDesksGetWorkflowChoices()),
      providesTags: [QueryTags.StatusWorkflow],
    }),

    // Not cached: the counts are read for one review, and a request arriving meanwhile must show.
    previewIntakeDeskWorkflowChange: builder.query<
      ScopedWorkflowChangePreviewDto,
      { deskId: string; workflowId: string }
    >({
      queryFn: ({ deskId, workflowId }) =>
        fromApi(() =>
          intakeDesksPreviewWorkflowChange(deskId, {
            workflowId: workflowId,
          }),
        ),
      keepUnusedDataFor: 0,
    }),

    changeIntakeDeskWorkflow: builder.mutation<
      number,
      {
        deskId: string
        workflowId: string
        decisions: StatusRemapDecisionRequest[]
      }
    >({
      queryFn: ({ deskId, workflowId, decisions }) =>
        fromApi(() =>
          intakeDesksChangeWorkflow(deskId, {
            workflowId,
            decisions,
          }),
        ),
      // Settings → Status Workflows lists the assignments and marks the workflows in use, a request's arrival
      // statuses on this desk come from its workflow, and every request on the desk changed status: its
      // history, Activity and conversation gained an entry, and a move in or out of an open status changes the
      // ranking.
      invalidatesTags: unlessRefused((_result, { deskId }) => [
        { type: QueryTags.IntakeDesk, id: deskId },
        { type: QueryTags.WorkflowAssignment, id: 'LIST' },
        { type: QueryTags.StatusWorkflow, id: 'LIST' },
        QueryTags.IntakeRequest,
        QueryTags.StatusHistory,
        ...everyRequestHistoryTags,
        QueryTags.IntakeRequestScore,
      ]),
    }),

    getIntakeScoringModelChoices: builder.query<
      IntakeScoringModelChoiceDto[],
      void
    >({
      queryFn: () => fromApi(() => intakeDesksGetScoringModelChoices()),
      // Settings activates and archives models under this tag, which is what changes the choices.
      providesTags: [QueryTags.ScoringModel],
    }),

    // Which model a desk scores with decides what its requests are rated on and which scores rank together.
    changeIntakeDeskScoringModel: builder.mutation<
      void,
      ChangeIntakeDeskScoringModelArgs
    >({
      queryFn: ({ deskId, scoringModelId }) =>
        fromApi(() =>
          intakeDesksChangeScoringModel(deskId, {
            scoringModelId,
          }),
        ),
      invalidatesTags: unlessRefused((_result, { deskId }) => [
        { type: QueryTags.IntakeDesk, id: deskId },
        deskListTag,
        QueryTags.IntakeRequestScore,
      ]),
    }),

    getIntakeEstimationScaleChoices: builder.query<
      IntakeEstimationScaleChoiceDto[],
      void
    >({
      queryFn: () => fromApi(() => intakeDesksGetEstimationScaleChoices()),
      // Planning's scale settings change the choices, and invalidate this tag when they do.
      providesTags: [{ type: QueryTags.EstimationScale, id: 'LIST' }],
    }),

    // The desk's scale decides which values its requests' pages offer, so cached requests refresh too. Clearing
    // the open estimates records the change on each request.
    changeIntakeDeskEstimationScale: builder.mutation<
      void,
      ChangeIntakeDeskEstimationScaleArgs
    >({
      queryFn: ({ deskId, estimationScaleId, openEstimates }) =>
        fromApi(() =>
          intakeDesksChangeEstimationScale(deskId, {
            estimationScaleId,
            openEstimates,
          }),
        ),
      invalidatesTags: unlessRefused((_result, { deskId }) => [
        { type: QueryTags.IntakeDesk, id: deskId },
        deskListTag,
        QueryTags.IntakeRequest,
        QueryTags.IntakeRequestEstimate,
        ...everyRequestHistoryTags,
      ]),
    }),

    // Not cached: the counts are read for one change, and an estimate given meanwhile must show.
    getIntakeDeskOpenEstimates: builder.query<
      IntakeDeskOpenEstimateCountDto[],
      string
    >({
      queryFn: (deskId) => fromApi(() => intakeDesksGetOpenEstimates(deskId)),
      keepUnusedDataFor: 0,
    }),

    getIntakeDeskRoles: builder.query<IntakeDeskRoleDto[], void>({
      queryFn: () => fromApi(() => intakeDesksGetRoles()),
      providesTags: [{ type: QueryTags.IntakeLookup, id: 'DESK-ROLES' }],
    }),

    createIntakeDesk: builder.mutation<ObjectIdAndKey, CreateIntakeDeskRequest>(
      {
        queryFn: (request) => fromApi(() => intakeDesksCreate(request)),
        invalidatesTags: unlessRefused([deskListTag]),
      },
    ),

    getIntakeDeskVisibilities: builder.query<IntakeDeskVisibilityDto[], void>({
      queryFn: () => fromApi(() => intakeDesksGetVisibilities()),
      providesTags: [{ type: QueryTags.IntakeLookup, id: 'VISIBILITIES' }],
    }),

    // With a desk, only the active channels it offers; otherwise the company list.
    getIntakeChannels: builder.query<
      IntakeChannelDto[],
      { includeArchived?: boolean; deskId?: string } | void
    >({
      queryFn: (args) =>
        fromApi(() =>
          intakeChannelsGetIntakeChannels({
            includeArchived: args?.includeArchived,
            deskId: args?.deskId,
          }),
        ),
      providesTags: [channelListTag],
    }),

    createIntakeChannel: builder.mutation<string, CreateIntakeChannelRequest>({
      queryFn: (request) => fromApi(() => intakeChannelsCreate(request)),
      invalidatesTags: unlessRefused([channelListTag]),
    }),

    // A rename shows on every request carrying the channel.
    updateIntakeChannel: builder.mutation<void, UpdateIntakeChannelRequest>({
      queryFn: (request) =>
        fromApi(() => intakeChannelsUpdate(request.id, request)),
      invalidatesTags: unlessRefused([channelListTag, QueryTags.IntakeRequest]),
    }),

    archiveIntakeChannel: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => intakeChannelsArchive(id)),
      invalidatesTags: unlessRefused([channelListTag]),
    }),

    restoreIntakeChannel: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => intakeChannelsRestore(id)),
      invalidatesTags: unlessRefused([channelListTag]),
    }),

    reorderIntakeChannels: builder.mutation<void, ReorderIntakeChannelsRequest>(
      {
        queryFn: (request) => fromApi(() => intakeChannelsReorder(request)),
        // Refreshes even when refused: the API refuses an order that does not list exactly the current
        // channels, which means the list it was dragged from is out of date.
        invalidatesTags: [channelListTag],
      },
    ),

    // Every signed-in user reads these: whoever sees a request sees its tags and can filter on them. With a
    // desk, only the active categories it offers its agents.
    getIntakeRequestTagCategories: builder.query<
      IntakeRequestTagCategoryDto[],
      { includeInactive?: boolean; deskId?: string } | void
    >({
      queryFn: (args) =>
        fromApi(() =>
          intakeRequestTagCategoriesGetIntakeRequestTagCategories({
            includeInactive: args?.includeInactive,
            deskId: args?.deskId,
          }),
        ),
      providesTags: [tagCategoryListTag],
    }),

    createIntakeRequestTagCategory: builder.mutation<
      string,
      CreateIntakeRequestTagCategoryRequest
    >({
      queryFn: (request) =>
        fromApi(() => intakeRequestTagCategoriesCreate(request)),
      invalidatesTags: unlessRefused([tagCategoryListTag]),
    }),

    // A rename shows on every request tagged in the category.
    updateIntakeRequestTagCategory: builder.mutation<
      void,
      UpdateIntakeRequestTagCategoryRequest
    >({
      queryFn: (request) =>
        fromApi(() => intakeRequestTagCategoriesUpdate(request.id, request)),
      invalidatesTags: unlessRefused([
        tagCategoryListTag,
        QueryTags.IntakeRequest,
      ]),
    }),

    setIntakeRequestTagCategoryActive: builder.mutation<
      void,
      { id: string; isActive: boolean }
    >({
      queryFn: ({ id, isActive }) =>
        fromApi(() =>
          intakeRequestTagCategoriesSetActive(id, {
            isActive,
          }),
        ),
      invalidatesTags: unlessRefused([tagCategoryListTag]),
    }),

    // Requests list their tags in category order.
    reorderIntakeRequestTagCategories: builder.mutation<
      void,
      ReorderIntakeRequestTagCategoriesRequest
    >({
      queryFn: (request) =>
        fromApi(() => intakeRequestTagCategoriesReorder(request)),
      // The list refreshes even when refused: the API refuses an order that does not list exactly the current
      // categories, which means the list it was dragged from is out of date. Requests change only on success.
      invalidatesTags: (result, error, arg) => [
        tagCategoryListTag,
        ...unlessRefused([QueryTags.IntakeRequest])(result, error, arg),
      ],
    }),

    deleteIntakeRequestTagCategory: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => intakeRequestTagCategoriesDelete(id)),
      // Every desk that offered the category drops it, moving to a new revision.
      invalidatesTags: unlessRefused([
        tagCategoryListTag,
        QueryTags.IntakeDesk,
      ]),
    }),

    addIntakeRequestTag: builder.mutation<
      string,
      AddIntakeRequestTagRequest & { categoryId: string }
    >({
      queryFn: ({ categoryId, ...request }) =>
        fromApi(() => intakeRequestTagCategoriesAddTag(categoryId, request)),
      invalidatesTags: unlessRefused([tagCategoryListTag]),
    }),

    // A rename shows on every request carrying the tag.
    updateIntakeRequestTag: builder.mutation<
      void,
      UpdateIntakeRequestTagRequest & IntakeRequestTagCategoryTagArgs
    >({
      queryFn: ({ categoryId, tagId, ...request }) =>
        fromApi(() =>
          intakeRequestTagCategoriesUpdateTag(categoryId, tagId, request),
        ),
      invalidatesTags: unlessRefused([
        tagCategoryListTag,
        QueryTags.IntakeRequest,
      ]),
    }),

    setIntakeRequestTagActive: builder.mutation<
      void,
      IntakeRequestTagCategoryTagArgs & { isActive: boolean }
    >({
      queryFn: ({ categoryId, tagId, isActive }) =>
        fromApi(() =>
          intakeRequestTagCategoriesSetTagActive(categoryId, tagId, {
            isActive,
          }),
        ),
      invalidatesTags: unlessRefused([tagCategoryListTag]),
    }),

    deleteIntakeRequestTag: builder.mutation<
      void,
      IntakeRequestTagCategoryTagArgs
    >({
      queryFn: ({ categoryId, tagId }) =>
        fromApi(() => intakeRequestTagCategoriesDeleteTag(categoryId, tagId)),
      invalidatesTags: unlessRefused([tagCategoryListTag]),
    }),

    // Changes the request, its activity, every list it appears in, and the tag counts.
    tagIntakeRequest: builder.mutation<void, IntakeRequestTagArgs>({
      queryFn: ({ requestId, tagId }) =>
        fromApi(() => intakeRequestsTag(requestId, tagId)),
      invalidatesTags: unlessRefused((_result, { requestId }) => [
        ...requestTags(requestId),
        listTag,
        tagCategoryListTag,
      ]),
    }),

    untagIntakeRequest: builder.mutation<void, IntakeRequestTagArgs>({
      queryFn: ({ requestId, tagId }) =>
        fromApi(() => intakeRequestsUntag(requestId, tagId)),
      invalidatesTags: unlessRefused((_result, { requestId }) => [
        ...requestTags(requestId),
        listTag,
        tagCategoryListTag,
      ]),
    }),

    // Returns the id of the tag applied, which may be a free tag created for the name.
    tagIntakeRequestByName: builder.mutation<
      string,
      TagIntakeRequestByNameArgs
    >({
      queryFn: ({ requestId, name }) =>
        fromApi(() =>
          intakeRequestsTagByName(requestId, {
            name,
          }),
        ),
      invalidatesTags: unlessRefused((_result, { requestId }) => [
        ...requestTags(requestId),
        listTag,
        tagCategoryListTag,
      ]),
    }),

    // Tagged with the categories' list: every change that moves tag counts already
    // invalidates it, and free tags come and go with those same changes.
    searchIntakeRequestTags: builder.query<
      IntakeRequestTagListItemDto[],
      SearchIntakeRequestTagsArgs | void
    >({
      queryFn: (args) =>
        fromApi(() =>
          intakeRequestTagsSearch({
            search: args?.search,
            isFree: args?.isFree,
            includeInactive: args?.includeInactive,
          }),
        ),
      providesTags: [tagCategoryListTag],
    }),

    // A rename shows on every request carrying the tag.
    updateFreeIntakeRequestTag: builder.mutation<
      void,
      UpdateFreeIntakeRequestTagRequest & { id: string }
    >({
      queryFn: ({ id, ...request }) =>
        fromApi(() => intakeRequestTagsUpdateFreeTag(id, request)),
      invalidatesTags: unlessRefused([
        tagCategoryListTag,
        QueryTags.IntakeRequest,
      ]),
    }),

    // Retags requests on every desk, so every request and its activity may change.
    mergeIntakeRequestTag: builder.mutation<void, MergeIntakeRequestTagArgs>({
      queryFn: ({ id, targetTagId }) =>
        fromApi(() =>
          intakeRequestTagsMerge(id, {
            targetTagId,
          }),
        ),
      invalidatesTags: unlessRefused([
        tagCategoryListTag,
        QueryTags.IntakeRequest,
        ...everyRequestHistoryTags,
      ]),
    }),

    // Takes the tag off every request carrying it.
    deleteFreeIntakeRequestTag: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => intakeRequestTagsDeleteFreeTag(id)),
      invalidatesTags: unlessRefused([
        tagCategoryListTag,
        QueryTags.IntakeRequest,
        ...everyRequestHistoryTags,
      ]),
    }),

    getIntakeEmployeeOptions: builder.query<EmployeeNavigationDto[], void>({
      queryFn: () => fromApi(() => intakeEmployeeOptionsGetEmployeeOptions()),
      providesTags: [{ type: QueryTags.IntakeEmployeeOption, id: 'LIST' }],
    }),
  }),
})

export const {
  useGetIntakeRequestsQuery,
  useGetIntakeRequestQuery,
  useGetIntakeRequestActivitiesQuery,
  useLazyGetIntakeRequestActivitiesQuery,
  useCreateIntakeRequestMutation,
  useUpdateIntakeRequestMutation,
  useAddIntakeRequestParticipantMutation,
  useRemoveIntakeRequestParticipantMutation,
  useAddIntakeRequestOutcomeMutation,
  useRemoveIntakeRequestOutcomeMutation,
  useSetIntakeRequestOutcomeDeliverablesMutation,
  useGetIntakeRequestProjectDeliverablesQuery,
  useGetProjectIntakeRequestsQuery,
  useGetWorkItemIntakeRequestsQuery,
  useGetNeedByBasesQuery,
  useGetNeedByBasisFamiliesQuery,
  useGetIntakeDesksQuery,
  useGetIntakeDeskQuery,
  useGetIntakeDeskVisibilitiesQuery,
  useGetIntakeDeskRolesQuery,
  useGetIntakeDeskWorkflowQuery,
  useGetIntakeWorkflowChoicesQuery,
  useChangeIntakeDeskWorkflowMutation,
  usePreviewIntakeDeskWorkflowChangeQuery,
  useCreateIntakeDeskMutation,
  useUpdateIntakeDeskMutation,
  useDeleteIntakeDeskMutation,
  useRerouteIntakeRequestMutation,
  useGetIntakeDeskWorkflowsQuery,
  useChangeIntakeRequestAssigneeMutation,
  useGetIntakeRequestArrivalStatusesQuery,
  useGetIntakeRequestStatusOptionsQuery,
  useChangeIntakeRequestStatusMutation,
  useWithdrawIntakeRequestMutation,
  useGetIntakeRequestStatusHistoryQuery,
  useGetIntakeRequestStatusWorkflowQuery,
  useGetIntakeChannelsQuery,
  useCreateIntakeChannelMutation,
  useUpdateIntakeChannelMutation,
  useArchiveIntakeChannelMutation,
  useRestoreIntakeChannelMutation,
  useReorderIntakeChannelsMutation,
  useGetIntakeRequestTagCategoriesQuery,
  useCreateIntakeRequestTagCategoryMutation,
  useUpdateIntakeRequestTagCategoryMutation,
  useSetIntakeRequestTagCategoryActiveMutation,
  useReorderIntakeRequestTagCategoriesMutation,
  useDeleteIntakeRequestTagCategoryMutation,
  useAddIntakeRequestTagMutation,
  useUpdateIntakeRequestTagMutation,
  useSetIntakeRequestTagActiveMutation,
  useDeleteIntakeRequestTagMutation,
  useTagIntakeRequestMutation,
  useUntagIntakeRequestMutation,
  useTagIntakeRequestByNameMutation,
  useSearchIntakeRequestTagsQuery,
  useUpdateFreeIntakeRequestTagMutation,
  useMergeIntakeRequestTagMutation,
  useDeleteFreeIntakeRequestTagMutation,
  useGetIntakeEmployeeOptionsQuery,
  useGetIntakeRequestScoresQuery,
  useGetIntakeRequestScoringQuery,
  useScoreIntakeRequestMutation,
  usePreviewIntakeRequestScoreMutation,
  useGetIntakeScoringModelChoicesQuery,
  useChangeIntakeDeskScoringModelMutation,
  useGetIntakeRequestEstimatesQuery,
  useGetIntakeRequestOutcomesQuery,
  useStartIntakeDeskPokerSessionMutation,
  useAddIntakeRequestsToPokerSessionMutation,
  useChangeIntakeRequestEstimateMutation,
  useGetIntakeEstimationScaleChoicesQuery,
  useChangeIntakeDeskEstimationScaleMutation,
  useGetIntakeDeskOpenEstimatesQuery,
} = demandManagementApi
