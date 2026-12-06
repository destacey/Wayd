import {
  releasesCorrectDates,
  releasesDelete,
  releasesGetActivities,
  releasesGetRelease,
  releasesGetReleases,
  releasesGetStatusHistory,
  releasesGetStatusWorkflow,
  releasesGetWorkflowActions,
  releasesMarkReleased,
  releasesMoveTargetDate,
  releasesPlan,
  releasesRevert,
  releasesSetContents,
  releasesUpdate,
  releasesWithdraw,
} from '@/src/services/api/releases'
import { apiSlice } from '../apiSlice'
import {
  CorrectReleaseDatesRequest,
  DeliveryWorkflowActionDto,
  MarkReleaseReleasedRequest,
  MoveReleaseTargetDateRequest,
  ObjectIdAndKey,
  PlanReleaseRequest,
  ReleaseDto,
  RevertReleaseRequest,
  SetReleaseContentsRequest,
  StatusTransitionDto,
  StatusWorkflowDetailsDto,
  UpdateReleaseRequest,
  WithdrawReleaseRequest,
  PagedResponseOfActivityLogDto,
  StatusCategory,
} from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'

export interface GetReleasesRequest {
  productId?: string
  statusCategory?: StatusCategory[]
  containingVersionId?: string
}

/**
 * The release's Activity, which every change to it adds to. The detail page reads Activity by the
 * release's id.
 */
const releaseActivityTags = (id: string) => [
  { type: QueryTags.ActivityLog, id },
]

/**
 * Tags every query and mutation touches for one release.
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
export const releaseTags = (id: string, cacheKey: number) => [
  { type: QueryTags.Release, id: 'LIST' },
  { type: QueryTags.Release, id },
  { type: QueryTags.StatusHistory, id },
  { type: QueryTags.StatusHistory, id: String(cacheKey) },
  ...releaseActivityTags(id),
]

export const releasesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    /**
     * Releases, unannounced first and then newest announced.
     *
     * `productId` deliberately excludes releases that name no product: one spanning product lines
     * belongs to no single product, so listing it under one would misstate what that product
     * announced.
     *
     * `containingVersionId` matches a version reached by either route — carried directly, or shipped
     * inside one of the release's packages — which is what makes "where was this announced?"
     * answerable from a version.
     */
    getReleases: builder.query<ReleaseDto[], GetReleasesRequest | undefined>({
      queryFn: (request = {}) =>
        fromApi(() =>
          releasesGetReleases({
            productId: request.productId,
            statusCategory: request.statusCategory,
            containingVersionId: request.containingVersionId,
          }),
        ),
      providesTags: () => [{ type: QueryTags.Release, id: 'LIST' }],
    }),
    getRelease: builder.query<ReleaseDto, string>({
      queryFn: (idOrKey) => fromApi(() => releasesGetRelease(idOrKey)),
      // Tag by both the resolved id and the original arg (key). The detail page fetches by key, while
      // every mutation names the release by id: without the id tag the page would never refetch.
      providesTags: (result, error, arg) => [
        ...(result ? [{ type: QueryTags.Release, id: result.id }] : []),
        { type: QueryTags.Release, id: arg },
      ],
    }),
    getReleaseStatusHistory: builder.query<StatusTransitionDto[], string>({
      queryFn: (idOrKey) => fromApi(() => releasesGetStatusHistory(idOrKey)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.StatusHistory, id: arg },
      ],
    }),
    /**
     * The workflow the release moves through, to draw its history on. Tagged with the history too: a
     * reassignment records a transition, which is what moves the release onto another workflow.
     */
    getReleaseStatusWorkflow: builder.query<StatusWorkflowDetailsDto, string>({
      queryFn: (idOrKey) => fromApi(() => releasesGetStatusWorkflow(idOrKey)),
      providesTags: (result, error, arg) => [
        ...(result ? [{ type: QueryTags.StatusWorkflow, id: result.id }] : []),
        { type: QueryTags.StatusHistory, id: arg },
      ],
    }),
    /**
     * The lifecycle actions the release's workflow allows from its current status.
     *
     * Tagged as the release's status history, which every status change already invalidates: the
     * answer moves whenever the status does.
     */
    getReleaseWorkflowActions: builder.query<
      DeliveryWorkflowActionDto[],
      string
    >({
      queryFn: (idOrKey) => fromApi(() => releasesGetWorkflowActions(idOrKey)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.StatusHistory, id: arg },
      ],
    }),
    planRelease: builder.mutation<ObjectIdAndKey, PlanReleaseRequest>({
      queryFn: (request) => fromApi(() => releasesPlan(request)),
      invalidatesTags: unlessRefused([{ type: QueryTags.Release, id: 'LIST' }]),
    }),
    updateRelease: builder.mutation<
      void,
      { id: string; cacheKey: number; request: UpdateReleaseRequest }
    >({
      queryFn: ({ id, request }) => fromApi(() => releasesUpdate(id, request)),
      // Every incident: those linking the release show its label, and the incidents filter lists it.
      invalidatesTags: unlessRefused((result, arg) => [
        ...releaseTags(arg.id, arg.cacheKey),
        QueryTags.Incident,
      ]),
    }),
    /**
     * Replaces everything the release announces, both routes at once.
     *
     * One mutation rather than two because the rule that a version is announced once spans the two
     * routes: sent separately, each half would be judged against a release only half-changed, and
     * moving a version into the package that carries it would depend on which half went first.
     */
    setReleaseContents: builder.mutation<
      void,
      { id: string; cacheKey: number; request: SetReleaseContentsRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => releasesSetContents(id, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        releaseTags(arg.id, arg.cacheKey),
      ),
    }),
    moveReleaseTargetDate: builder.mutation<
      void,
      { id: string; cacheKey: number; request: MoveReleaseTargetDateRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => releasesMoveTargetDate(id, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        releaseTags(arg.id, arg.cacheKey),
      ),
    }),
    /**
     * Corrects recorded dates without moving the release's status.
     *
     * Invalidates the release but not its status history, which a correction leaves untouched.
     */
    correctReleaseDates: builder.mutation<
      void,
      { id: string; request: CorrectReleaseDatesRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => releasesCorrectDates(id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.Release, id: 'LIST' },
        { type: QueryTags.Release, id: arg.id },
        ...releaseActivityTags(arg.id),
      ]),
    }),
    markReleaseReleased: builder.mutation<
      void,
      { id: string; cacheKey: number; request: MarkReleaseReleasedRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => releasesMarkReleased(id, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        releaseTags(arg.id, arg.cacheKey),
      ),
    }),
    withdrawRelease: builder.mutation<
      void,
      { id: string; cacheKey: number; request: WithdrawReleaseRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => releasesWithdraw(id, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        releaseTags(arg.id, arg.cacheKey),
      ),
    }),
    /**
     * Deletes a release. The packages it listed become deletable once no release lists them, so their
     * cache is invalidated with it. Only lists: invalidating the deleted release's own tags refetches
     * its page, still mounted until the redirect lands, and every one of those queries 404s.
     */
    deleteRelease: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => releasesDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.Release, id: 'LIST' },
        { type: QueryTags.ReleasePackage, id: 'LIST' },
      ]),
    }),
    /**
     * Records that a release marked as announced was not in fact announced.
     *
     * Distinct from withdrawing: that retracts an announcement which really happened and is terminal,
     * while this says the record was wrong and moves the release back to a live status.
     */
    revertRelease: builder.mutation<
      void,
      { id: string; cacheKey: number; request: RevertReleaseRequest }
    >({
      queryFn: ({ id, request }) => fromApi(() => releasesRevert(id, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        releaseTags(arg.id, arg.cacheKey),
      ),
    }),

    getReleaseActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          releasesGetActivities(String(idOrKey), {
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
  useGetReleasesQuery,
  useGetReleaseQuery,
  useGetReleaseStatusHistoryQuery,
  useGetReleaseStatusWorkflowQuery,
  useGetReleaseWorkflowActionsQuery,
  usePlanReleaseMutation,
  useUpdateReleaseMutation,
  useSetReleaseContentsMutation,
  useMoveReleaseTargetDateMutation,
  useCorrectReleaseDatesMutation,
  useMarkReleaseReleasedMutation,
  useWithdrawReleaseMutation,
  useDeleteReleaseMutation,
  useRevertReleaseMutation,
  useGetReleaseActivitiesQuery,
  useLazyGetReleaseActivitiesQuery,
} = releasesApi
