import {
  businessOrganizationTypesActivate,
  businessOrganizationTypesCreate,
  businessOrganizationTypesDeactivate,
  businessOrganizationTypesDelete,
  businessOrganizationTypesGetList,
  businessOrganizationTypesReorder,
  businessOrganizationTypesUpdate,
} from '@/src/services/api/business-organization-types'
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
  BusinessOrganizationTypeDto,
  BusinessOrganizationTypeRequest,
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

const typeListTag = {
  type: QueryTags.BusinessOrganizationType,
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

/** What changing an organization type refreshes: the types, and every record naming one. */
const typeWriteTags = [typeListTag, QueryTags.BusinessOrganization]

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
      invalidatesTags: unlessRefused([...organizationWriteTags, typeListTag]),
    }),

    updateBusinessOrganization: builder.mutation<
      void,
      { id: string; request: UpdateBusinessOrganizationRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => businessOrganizationsUpdate(id, request)),
      invalidatesTags: unlessRefused([...organizationWriteTags, typeListTag]),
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
        typeListTag,
        ...(result === undefined ? [id, ...parentIds] : parentIds).map(
          (organizationId) => ({
            type: QueryTags.BusinessOrganization,
            id: organizationId,
          }),
        ),
      ]),
    }),

    getBusinessOrganizationTypes: builder.query<
      BusinessOrganizationTypeDto[],
      { includeInactive: boolean }
    >({
      queryFn: ({ includeInactive }) =>
        fromApi(() => businessOrganizationTypesGetList({ includeInactive })),
      providesTags: [typeListTag],
    }),

    createBusinessOrganizationType: builder.mutation<
      string,
      BusinessOrganizationTypeRequest
    >({
      queryFn: (request) =>
        fromApi(() => businessOrganizationTypesCreate(request)),
      invalidatesTags: unlessRefused([typeListTag]),
    }),

    updateBusinessOrganizationType: builder.mutation<
      void,
      { id: string; request: BusinessOrganizationTypeRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => businessOrganizationTypesUpdate(id, request)),
      invalidatesTags: unlessRefused(typeWriteTags),
    }),

    setBusinessOrganizationTypeActive: builder.mutation<
      void,
      { id: string; isActive: boolean }
    >({
      queryFn: ({ id, isActive }) =>
        fromApi(() =>
          isActive
            ? businessOrganizationTypesActivate(id)
            : businessOrganizationTypesDeactivate(id),
        ),
      invalidatesTags: unlessRefused([typeListTag]),
    }),

    deleteBusinessOrganizationType: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => businessOrganizationTypesDelete(id)),
      invalidatesTags: unlessRefused([typeListTag]),
    }),

    reorderBusinessOrganizationTypes: builder.mutation<void, string[]>({
      queryFn: (typeIds) =>
        fromApi(() => businessOrganizationTypesReorder({ typeIds })),
      invalidatesTags: unlessRefused([typeListTag]),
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
  useGetBusinessOrganizationTypesQuery,
  useCreateBusinessOrganizationTypeMutation,
  useUpdateBusinessOrganizationTypeMutation,
  useSetBusinessOrganizationTypeActiveMutation,
  useDeleteBusinessOrganizationTypeMutation,
  useReorderBusinessOrganizationTypesMutation,
} = businessOrganizationsApi
