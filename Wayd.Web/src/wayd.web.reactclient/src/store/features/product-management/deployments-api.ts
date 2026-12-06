import { toInstant } from '@/src/utils/instant'
import {
  deploymentsDelete,
  deploymentsFail,
  deploymentsGetActivities,
  deploymentsGetDeployment,
  deploymentsGetDeployments,
  deploymentsGetStatusHistory,
  deploymentsGetStatusWorkflow,
  deploymentsRollBack,
  deploymentsStart,
  deploymentsSucceed,
} from '@/src/services/api/deployments'
import { apiSlice } from '../apiSlice'
import {
  DeploymentDto,
  EnvironmentCategory,
  FailDeploymentRequest,
  ObjectIdAndKey,
  RollBackDeploymentRequest,
  StartDeploymentRequest,
  StatusTransitionDto,
  StatusWorkflowDetailsDto,
  SucceedDeploymentRequest,
  PagedResponseOfActivityLogDto,
} from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'

export interface GetDeploymentsRequest {
  versionId?: string
  packageId?: string
  environmentId?: string
  environmentCategory?: EnvironmentCategory
  /**
   * ISO-8601, not a `Date`: query arguments become the Redux cache key, and a `Date` there is
   * non-serializable. Converted for the client in the queryFn below.
   */
  startedOnOrAfter?: string
}

/**
 * Recording an outcome also moves the delivery measures, which count completed production
 * deployments — so they are invalidated alongside the record itself.
 *
 * `cacheKey` is the deployment's short key, following the convention the app's other slices use, and
 * is required: a detail page queries its history by that key while a mutation holds only the id, so
 * invalidating one alone leaves the history stale.
 */
export const deploymentTags = (id: string, cacheKey: number) => [
  { type: QueryTags.Deployment, id: 'LIST' },
  { type: QueryTags.Deployment, id },
  { type: QueryTags.StatusHistory, id },
  { type: QueryTags.StatusHistory, id: String(cacheKey) },
  { type: QueryTags.DeliveryMetrics, id: 'LIST' },
  { type: QueryTags.ActivityLog, id },
]

/**
 * What a succeeded deployment can also change. One into production marks its version, or its
 * package and the versions it changes, as released — moving their status, history, Activity and
 * workflow actions, the released dates the releases carrying them show, and the delivery overview.
 * The client knows neither which records those are nor, here, the environment's category, so every
 * one is refreshed.
 */
export const productionReleaseTags = [
  QueryTags.Version,
  QueryTags.ReleasePackage,
  QueryTags.Release,
  QueryTags.StatusHistory,
  QueryTags.WorkflowActions,
  QueryTags.ActivityLog,
]

/** The environments, whose deployment counts move when a deployment is added or removed. */
const environmentCountTags = [
  { type: QueryTags.DeploymentEnvironment, id: 'LIST' },
]

export const deploymentsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getDeployments: builder.query<
      DeploymentDto[],
      GetDeploymentsRequest | undefined
    >({
      queryFn: (request = {}) =>
        fromApi(() =>
          deploymentsGetDeployments({
            versionId: request.versionId,
            packageId: request.packageId,
            environmentId: request.environmentId,
            environmentCategory: request.environmentCategory,
            startedOnOrAfter: request.startedOnOrAfter
              ? toInstant(new Date(request.startedOnOrAfter))
              : undefined,
          }),
        ),
      providesTags: () => [{ type: QueryTags.Deployment, id: 'LIST' }],
    }),
    getDeployment: builder.query<DeploymentDto, string>({
      queryFn: (id) => fromApi(() => deploymentsGetDeployment(id)),
      // Tag by both the resolved id and the original arg (key). The detail page fetches by key, while
      // every mutation names the deployment by id: without the id tag the page would never refetch.
      providesTags: (result, error, arg) => [
        ...(result ? [{ type: QueryTags.Deployment, id: result.id }] : []),
        { type: QueryTags.Deployment, id: arg },
      ],
    }),
    getDeploymentStatusHistory: builder.query<StatusTransitionDto[], string>({
      queryFn: (id) => fromApi(() => deploymentsGetStatusHistory(id)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.StatusHistory, id: arg },
      ],
    }),
    /**
     * The workflow the deployment moves through, to draw its history on. Tagged with the history too:
     * a reassignment records a transition, which is what moves the deployment onto another workflow.
     */
    getDeploymentStatusWorkflow: builder.query<
      StatusWorkflowDetailsDto,
      string
    >({
      queryFn: (idOrKey) =>
        fromApi(() => deploymentsGetStatusWorkflow(idOrKey)),
      providesTags: (result, error, arg) => [
        ...(result ? [{ type: QueryTags.StatusWorkflow, id: result.id }] : []),
        { type: QueryTags.StatusHistory, id: arg },
      ],
    }),
    startDeployment: builder.mutation<ObjectIdAndKey, StartDeploymentRequest>({
      queryFn: (request) => fromApi(() => deploymentsStart(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.Deployment, id: 'LIST' },
        { type: QueryTags.DeliveryMetrics, id: 'LIST' },
        ...environmentCountTags,
      ]),
    }),
    succeedDeployment: builder.mutation<
      void,
      { id: string; cacheKey: number; request: SucceedDeploymentRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => deploymentsSucceed(id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        ...deploymentTags(arg.id, arg.cacheKey),
        ...productionReleaseTags,
      ]),
    }),
    failDeployment: builder.mutation<
      void,
      { id: string; cacheKey: number; request: FailDeploymentRequest }
    >({
      queryFn: ({ id, request }) => fromApi(() => deploymentsFail(id, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        deploymentTags(arg.id, arg.cacheKey),
      ),
    }),
    rollBackDeployment: builder.mutation<
      void,
      { id: string; cacheKey: number; request: RollBackDeploymentRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => deploymentsRollBack(id, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        deploymentTags(arg.id, arg.cacheKey),
      ),
    }),

    // Only lists: invalidating the deleted record's own tags refetches its page, still mounted until
    // the redirect lands, and every one of those queries 404s.
    deleteDeployment: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => deploymentsDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.Deployment, id: 'LIST' },
        { type: QueryTags.DeliveryMetrics, id: 'LIST' },
        ...environmentCountTags,
      ]),
    }),

    getDeploymentActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          deploymentsGetActivities(String(idOrKey), {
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
  useGetDeploymentsQuery,
  useGetDeploymentQuery,
  useGetDeploymentStatusHistoryQuery,
  useGetDeploymentStatusWorkflowQuery,
  useStartDeploymentMutation,
  useSucceedDeploymentMutation,
  useFailDeploymentMutation,
  useRollBackDeploymentMutation,
  useDeleteDeploymentMutation,
  useGetDeploymentActivitiesQuery,
  useLazyGetDeploymentActivitiesQuery,
} = deploymentsApi
