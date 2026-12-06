import {
  versionsCorrectDates,
  versionsCut,
  versionsDelete,
  versionsGetActivities,
  versionsGetStatusHistory,
  versionsGetStatusWorkflow,
  versionsGetVersion,
  versionsGetVersions,
  versionsGetWorkflowActions,
  versionsMarkReleased,
  versionsMoveTargetDate,
  versionsPlan,
  versionsRevert,
  versionsUpdate,
  versionsWithdraw,
} from '@/src/services/api/versions'
import { apiSlice } from '../apiSlice'
import {
  CorrectVersionDatesRequest,
  CutVersionRequest,
  DeliveryWorkflowActionDto,
  MarkVersionReleasedRequest,
  RevertVersionReleaseRequest,
  MoveVersionTargetDateRequest,
  ObjectIdAndKey,
  PlanVersionRequest,
  VersionDto,
  StatusTransitionDto,
  StatusWorkflowDetailsDto,
  UpdateVersionRequest,
  WithdrawVersionRequest,
  PagedResponseOfActivityLogDto,
  StatusCategory,
} from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'

export interface GetVersionsRequest {
  productId?: string
  statusCategory?: StatusCategory[]
}

/**
 * Tags every query and mutation touches for one version.
 *
 * A status change moves the record, its place in the list, and its history all at once, so they
 * invalidate together rather than each mutation remembering the full set.
 *
 * `cacheKey` is the record's short key, following the convention the app's other slices use. It is
 * required rather than optional because the two sides of the cache address a record differently: a
 * detail page queries its history by the key in its URL, while a mutation holds only the id.
 * Invalidating one alone leaves the other's entry untouched and the history silently stale — and an
 * optional parameter would let a new call site reintroduce exactly that.
 */
export const versionTags = (id: string, cacheKey: number) => [
  { type: QueryTags.Version, id: 'LIST' },
  { type: QueryTags.Version, id },
  { type: QueryTags.StatusHistory, id },
  { type: QueryTags.StatusHistory, id: String(cacheKey) },
  { type: QueryTags.ActivityLog, id },
]

/**
 * Every release: a release lists each version it carries with the version's released date, and cannot
 * name which releases carry this one.
 */
const releasedDateTags = [QueryTags.Release]

/**
 * Tags a date correction invalidates for one version: the record, and the lifecycle actions its
 * workflow allows — which move when the cut moment is added or cleared, because a revert returns a
 * cut version to Ready and an uncut one to the start of its workflow. Not the status history, which
 * a correction leaves alone. Keyed by id and short key for the reason given on `versionTags`.
 */
export const correctedVersionDatesTags = (id: string, cacheKey: number) => [
  { type: QueryTags.Version, id: 'LIST' },
  { type: QueryTags.Version, id },
  { type: QueryTags.WorkflowActions, id },
  { type: QueryTags.WorkflowActions, id: String(cacheKey) },
  { type: QueryTags.ActivityLog, id },
  ...releasedDateTags,
]

export const versionsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    /**
     * Versions, newest first.
     *
     * There is no package filter here. A version carries no foreign key to the package it shipped
     * in — membership is the manifest's to record, so the question is asked from the packages side
     * with `containingVersionId`, which matches on manifest entries. (`containingProductId` is the
     * broader filter: every package carrying *any* version of a product.)
     */
    getVersions: builder.query<VersionDto[], GetVersionsRequest | undefined>({
      queryFn: (request = {}) =>
        fromApi(() =>
          versionsGetVersions({
            productId: request.productId,
            statusCategory: request.statusCategory,
          }),
        ),
      providesTags: () => [{ type: QueryTags.Version, id: 'LIST' }],
    }),
    getVersion: builder.query<VersionDto, string>({
      queryFn: (id) => fromApi(() => versionsGetVersion(id)),
      // Tag by both the resolved id and the original arg (key). The detail page fetches by key, while
      // every mutation names the version by id: without the id tag the page would never refetch.
      providesTags: (result, error, arg) => [
        ...(result ? [{ type: QueryTags.Version, id: result.id }] : []),
        { type: QueryTags.Version, id: arg },
      ],
    }),
    getVersionStatusHistory: builder.query<StatusTransitionDto[], string>({
      queryFn: (id) => fromApi(() => versionsGetStatusHistory(id)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.StatusHistory, id: arg },
      ],
    }),
    /**
     * The workflow the version moves through, to draw its history on. Tagged with the history too: a
     * reassignment records a transition, which is what moves the version onto another workflow.
     */
    getVersionStatusWorkflow: builder.query<StatusWorkflowDetailsDto, string>({
      queryFn: (idOrKey) => fromApi(() => versionsGetStatusWorkflow(idOrKey)),
      providesTags: (result, error, arg) => [
        ...(result ? [{ type: QueryTags.StatusWorkflow, id: result.id }] : []),
        { type: QueryTags.StatusHistory, id: arg },
      ],
    }),
    /**
     * The lifecycle actions the version's workflow allows from its current status.
     *
     * Tagged as the version's status history, which every status change already invalidates: the
     * answer moves whenever the status does. Its own tag covers the one change that moves the answer
     * without moving the status — a date correction adding or clearing the cut moment.
     */
    getVersionWorkflowActions: builder.query<
      DeliveryWorkflowActionDto[],
      string
    >({
      queryFn: (idOrKey) => fromApi(() => versionsGetWorkflowActions(idOrKey)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.StatusHistory, id: arg },
        { type: QueryTags.WorkflowActions, id: arg },
      ],
    }),
    planVersion: builder.mutation<ObjectIdAndKey, PlanVersionRequest>({
      queryFn: (request) => fromApi(() => versionsPlan(request)),
      invalidatesTags: unlessRefused([{ type: QueryTags.Version, id: 'LIST' }]),
    }),
    updateVersion: builder.mutation<
      void,
      { id: string; cacheKey: number; request: UpdateVersionRequest }
    >({
      queryFn: ({ id, request }) => fromApi(() => versionsUpdate(id, request)),
      // Releases, packages and deployments show the version's number, and cannot be named from here.
      // Deployments carry the rollout with them.
      invalidatesTags: unlessRefused((result, arg) => [
        ...versionTags(arg.id, arg.cacheKey),
        QueryTags.Release,
        QueryTags.ReleasePackage,
        QueryTags.Deployment,
      ]),
    }),
    moveVersionTargetDate: builder.mutation<
      void,
      { id: string; cacheKey: number; request: MoveVersionTargetDateRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => versionsMoveTargetDate(id, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        versionTags(arg.id, arg.cacheKey),
      ),
    }),
    /**
     * Corrects recorded dates without moving the version's status.
     *
     * See `correctedVersionDatesTags` for what it invalidates.
     */
    correctVersionDates: builder.mutation<
      void,
      { id: string; cacheKey: number; request: CorrectVersionDatesRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => versionsCorrectDates(id, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        correctedVersionDatesTags(arg.id, arg.cacheKey),
      ),
    }),
    cutVersion: builder.mutation<
      void,
      { id: string; cacheKey: number; request: CutVersionRequest }
    >({
      queryFn: ({ id, request }) => fromApi(() => versionsCut(id, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        versionTags(arg.id, arg.cacheKey),
      ),
    }),
    markVersionReleased: builder.mutation<
      void,
      { id: string; cacheKey: number; request: MarkVersionReleasedRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => versionsMarkReleased(id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        ...versionTags(arg.id, arg.cacheKey),
        ...releasedDateTags,
      ]),
    }),
    withdrawVersion: builder.mutation<
      void,
      { id: string; cacheKey: number; request: WithdrawVersionRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => versionsWithdraw(id, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        versionTags(arg.id, arg.cacheKey),
      ),
    }),
    /**
     * Deletes a version and every deployment of it, so the deployment list and the delivery measures
     * are invalidated with it. Only lists: invalidating the deleted version's own tags refetches its
     * page, still mounted until the redirect lands, and every one of those queries 404s.
     */
    deleteVersion: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => versionsDelete(id)),
      // The environments too, whose deployment counts drop.
      invalidatesTags: unlessRefused([
        { type: QueryTags.Version, id: 'LIST' },
        { type: QueryTags.Deployment, id: 'LIST' },
        { type: QueryTags.DeliveryMetrics, id: 'LIST' },
        { type: QueryTags.DeploymentEnvironment, id: 'LIST' },
      ]),
    }),
    /**
     * Records that a version marked as shipped did not in fact ship.
     *
     * Distinct from withdrawing: that pulls a version which really shipped and is terminal, while this
     * says the record was wrong and moves the version back to a live status.
     */
    revertVersion: builder.mutation<
      void,
      { id: string; cacheKey: number; request: RevertVersionReleaseRequest }
    >({
      queryFn: ({ id, request }) => fromApi(() => versionsRevert(id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        ...versionTags(arg.id, arg.cacheKey),
        ...releasedDateTags,
      ]),
    }),

    getVersionActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          versionsGetActivities(String(idOrKey), {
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
  useGetVersionsQuery,
  useGetVersionQuery,
  useGetVersionStatusHistoryQuery,
  useGetVersionStatusWorkflowQuery,
  useGetVersionWorkflowActionsQuery,
  usePlanVersionMutation,
  useUpdateVersionMutation,
  useMoveVersionTargetDateMutation,
  useCorrectVersionDatesMutation,
  useCutVersionMutation,
  useMarkVersionReleasedMutation,
  useWithdrawVersionMutation,
  useDeleteVersionMutation,
  useRevertVersionMutation,
  useGetVersionActivitiesQuery,
  useLazyGetVersionActivitiesQuery,
} = versionsApi
