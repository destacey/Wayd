import {
  businessOrganizationLevelLabelsActivate,
  businessOrganizationLevelLabelsCreate,
  businessOrganizationLevelLabelsDeactivate,
  businessOrganizationLevelLabelsDelete,
  businessOrganizationLevelLabelsGetList,
  businessOrganizationLevelLabelsReorder,
  businessOrganizationLevelLabelsUpdate,
} from '@/src/services/api/business-organization-level-labels'
import {
  businessOrganizationsCancelMove,
  businessOrganizationsCorrectEnd,
  businessOrganizationsCorrectParentPeriod,
  businessOrganizationsCreate,
  businessOrganizationsDelete,
  businessOrganizationsEnd,
  businessOrganizationsGet,
  businessOrganizationsGetActivities,
  businessOrganizationsGetList,
  businessOrganizationsGetTeams,
  businessOrganizationsGetTree,
  businessOrganizationsMove,
  businessOrganizationsReinstate,
  businessOrganizationsUpdate,
} from '@/src/services/api/business-organizations'
import {
  BusinessOrganizationDetailsDto,
  BusinessOrganizationLevelLabelDto,
  BusinessOrganizationLevelLabelRequest,
  BusinessOrganizationListDto,
  BusinessOrganizationTreeDto,
  CorrectBusinessOrganizationParentPeriodRequest,
  CreateBusinessOrganizationRequest,
  EndBusinessOrganizationRequest,
  MoveBusinessOrganizationRequest,
  ObjectIdAndKey,
  OwnedTeamDto,
  PagedResponseOfActivityLogDto,
  UpdateBusinessOrganizationRequest,
} from '@/src/services/api/wayd.schemas'
import type { CalendarDate } from '@/src/utils'
import { apiSlice } from '../apiSlice'
import { fromApi, unlessRefused } from '../from-api'
import { QueryTags } from '../query-tags'
import { ownerDependentTags } from './record-owners-api'

const listTag = { type: QueryTags.BusinessOrganization, id: 'LIST' } as const

const labelListTag = {
  type: QueryTags.BusinessOrganizationLevelLabel,
  id: 'LIST',
} as const

/**
 * What changing an organization refreshes: every tree, list, record and
 * Activity. A move changes the ancestors of everything beneath, and is filed
 * in the Activity of both parents. The records it owns show its name, and pass
 * to a successor when it ends.
 */
const organizationWriteTags = [
  QueryTags.BusinessOrganization,
  ...ownerDependentTags,
]

/**
 * What an end refreshes. A handover is filed in the Activity of every record it
 * passes on, which only the server knows.
 */
const endWriteTags = [...organizationWriteTags, QueryTags.ActivityLog]

/** What changing a level label refreshes: the labels, and every record naming one. */
const labelWriteTags = [labelListTag, QueryTags.BusinessOrganization]

export const businessOrganizationsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    /** The tree on a day; without one, on the server's today. */
    getBusinessOrganizationTree: builder.query<
      BusinessOrganizationTreeDto,
      CalendarDate | undefined
    >({
      queryFn: (asAt) => fromApi(() => businessOrganizationsGetTree({ asAt })),
      providesTags: [listTag],
    }),

    getBusinessOrganizations: builder.query<
      BusinessOrganizationListDto[],
      { includeEnded: boolean }
    >({
      queryFn: ({ includeEnded }) =>
        fromApi(() => businessOrganizationsGetList({ includeEnded })),
      providesTags: [listTag],
    }),

    getBusinessOrganization: builder.query<
      BusinessOrganizationDetailsDto,
      string
    >({
      queryFn: (idOrKey) => fromApi(() => businessOrganizationsGet(idOrKey)),
      providesTags: (result) =>
        result
          ? [{ type: QueryTags.BusinessOrganization, id: result.id }]
          : [QueryTags.BusinessOrganization],
    }),

    getBusinessOrganizationActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          businessOrganizationsGetActivities(String(idOrKey), {
            page,
            pageSize,
          }),
        ),
      providesTags: (_result, _error, { idOrKey }) => [
        { type: QueryTags.BusinessOrganization, id: String(idOrKey) },
      ],
    }),

    /** The top of each team graph the organization owns today. */
    getBusinessOrganizationTeams: builder.query<OwnedTeamDto[], string>({
      queryFn: (id) => fromApi(() => businessOrganizationsGetTeams(id)),
      providesTags: [QueryTags.RecordOwner],
    }),

    createBusinessOrganization: builder.mutation<
      ObjectIdAndKey,
      CreateBusinessOrganizationRequest
    >({
      queryFn: (request) => fromApi(() => businessOrganizationsCreate(request)),
      invalidatesTags: unlessRefused([...organizationWriteTags, labelListTag]),
    }),

    updateBusinessOrganization: builder.mutation<
      void,
      { id: string; request: UpdateBusinessOrganizationRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => businessOrganizationsUpdate(id, request)),
      invalidatesTags: unlessRefused([...organizationWriteTags, labelListTag]),
    }),

    moveBusinessOrganization: builder.mutation<
      void,
      { id: string; request: MoveBusinessOrganizationRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => businessOrganizationsMove(id, request)),
      invalidatesTags: unlessRefused(organizationWriteTags),
    }),

    correctBusinessOrganizationParentPeriod: builder.mutation<
      void,
      {
        id: string
        periodId: string
        request: CorrectBusinessOrganizationParentPeriodRequest
      }
    >({
      queryFn: ({ id, periodId, request }) =>
        fromApi(() =>
          businessOrganizationsCorrectParentPeriod(id, periodId, request),
        ),
      invalidatesTags: unlessRefused(organizationWriteTags),
    }),

    cancelBusinessOrganizationMove: builder.mutation<
      void,
      { id: string; periodId: string }
    >({
      queryFn: ({ id, periodId }) =>
        fromApi(() => businessOrganizationsCancelMove(id, periodId)),
      invalidatesTags: unlessRefused(organizationWriteTags),
    }),

    endBusinessOrganization: builder.mutation<
      void,
      { id: string; request: EndBusinessOrganizationRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => businessOrganizationsEnd(id, request)),
      invalidatesTags: unlessRefused(endWriteTags),
    }),

    correctBusinessOrganizationEnd: builder.mutation<
      void,
      { id: string; request: EndBusinessOrganizationRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => businessOrganizationsCorrectEnd(id, request)),
      invalidatesTags: unlessRefused(endWriteTags),
    }),

    reinstateBusinessOrganization: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => businessOrganizationsReinstate(id)),
      invalidatesTags: unlessRefused(organizationWriteTags),
    }),

    // The deleted record is left alone: its page is still open, and reloading
    // it would find nothing. One the server could not delete is reloaded. The
    // parents it had lose a child, and gain an entry in their Activity.
    deleteBusinessOrganization: builder.mutation<
      void,
      { id: string; parentIds: string[] }
    >({
      queryFn: ({ id }) => fromApi(() => businessOrganizationsDelete(id)),
      invalidatesTags: unlessRefused((result, { id, parentIds }) => [
        listTag,
        labelListTag,
        ...(result === undefined ? [id, ...parentIds] : parentIds).map(
          (organizationId) => ({
            type: QueryTags.BusinessOrganization,
            id: organizationId,
          }),
        ),
      ]),
    }),

    getBusinessOrganizationLevelLabels: builder.query<
      BusinessOrganizationLevelLabelDto[],
      { includeInactive: boolean }
    >({
      queryFn: ({ includeInactive }) =>
        fromApi(() =>
          businessOrganizationLevelLabelsGetList({ includeInactive }),
        ),
      providesTags: [labelListTag],
    }),

    createBusinessOrganizationLevelLabel: builder.mutation<
      string,
      BusinessOrganizationLevelLabelRequest
    >({
      queryFn: (request) =>
        fromApi(() => businessOrganizationLevelLabelsCreate(request)),
      invalidatesTags: unlessRefused([labelListTag]),
    }),

    updateBusinessOrganizationLevelLabel: builder.mutation<
      void,
      { id: string; request: BusinessOrganizationLevelLabelRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => businessOrganizationLevelLabelsUpdate(id, request)),
      invalidatesTags: unlessRefused(labelWriteTags),
    }),

    setBusinessOrganizationLevelLabelActive: builder.mutation<
      void,
      { id: string; isActive: boolean }
    >({
      queryFn: ({ id, isActive }) =>
        fromApi(() =>
          isActive
            ? businessOrganizationLevelLabelsActivate(id)
            : businessOrganizationLevelLabelsDeactivate(id),
        ),
      invalidatesTags: unlessRefused([labelListTag]),
    }),

    deleteBusinessOrganizationLevelLabel: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => businessOrganizationLevelLabelsDelete(id)),
      invalidatesTags: unlessRefused([labelListTag]),
    }),

    reorderBusinessOrganizationLevelLabels: builder.mutation<void, string[]>({
      queryFn: (labelIds) =>
        fromApi(() => businessOrganizationLevelLabelsReorder({ labelIds })),
      invalidatesTags: unlessRefused([labelListTag]),
    }),
  }),
})

export const {
  useGetBusinessOrganizationTreeQuery,
  useGetBusinessOrganizationsQuery,
  useGetBusinessOrganizationQuery,
  useGetBusinessOrganizationTeamsQuery,
  useGetBusinessOrganizationActivitiesQuery,
  useLazyGetBusinessOrganizationActivitiesQuery,
  useCreateBusinessOrganizationMutation,
  useUpdateBusinessOrganizationMutation,
  useMoveBusinessOrganizationMutation,
  useCorrectBusinessOrganizationParentPeriodMutation,
  useCancelBusinessOrganizationMoveMutation,
  useEndBusinessOrganizationMutation,
  useCorrectBusinessOrganizationEndMutation,
  useReinstateBusinessOrganizationMutation,
  useDeleteBusinessOrganizationMutation,
  useGetBusinessOrganizationLevelLabelsQuery,
  useCreateBusinessOrganizationLevelLabelMutation,
  useUpdateBusinessOrganizationLevelLabelMutation,
  useSetBusinessOrganizationLevelLabelActiveMutation,
  useDeleteBusinessOrganizationLevelLabelMutation,
  useReorderBusinessOrganizationLevelLabelsMutation,
} = businessOrganizationsApi
