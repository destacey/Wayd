import {
  estimationScalesCreate,
  estimationScalesDelete,
  estimationScalesGetScale,
  estimationScalesGetScales,
  estimationScalesSetActiveStatus,
  estimationScalesUpdate,
} from '@/src/services/api/estimation-scales'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  CreateEstimationScaleRequest,
  EstimationScaleDetailsDto,
  EstimationScaleDto,
  ObjectIdAndKey,
  UpdateEstimationScaleRequest,
} from '@/src/services/api/wayd.schemas'

export const estimationScalesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getEstimationScales: builder.query<EstimationScaleDto[], boolean | void>({
      queryFn: (includeInactive) =>
        fromApi(() =>
          estimationScalesGetScales({
            includeInactive: includeInactive || undefined,
          }),
        ),
      providesTags: () => [{ type: QueryTags.EstimationScale, id: 'LIST' }],
    }),

    getEstimationScale: builder.query<EstimationScaleDetailsDto, string>({
      queryFn: (idOrKey: string) =>
        fromApi(() => estimationScalesGetScale(idOrKey)),
      providesTags: (result) => [
        { type: QueryTags.EstimationScale, id: result?.id },
      ],
    }),

    createEstimationScale: builder.mutation<
      ObjectIdAndKey,
      CreateEstimationScaleRequest
    >({
      queryFn: (request) => fromApi(() => estimationScalesCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.EstimationScale, id: 'LIST' },
      ]),
    }),

    updateEstimationScale: builder.mutation<void, UpdateEstimationScaleRequest>(
      {
        queryFn: (request) =>
          fromApi(() => estimationScalesUpdate(request.id, request)),
        invalidatesTags: unlessRefused((result, arg) => [
          { type: QueryTags.EstimationScale, id: 'LIST' },
          { type: QueryTags.EstimationScale, id: arg.id },
        ]),
      },
    ),

    setEstimationScaleActiveStatus: builder.mutation<
      void,
      { id: string; isActive: boolean }
    >({
      queryFn: (request) =>
        fromApi(() => estimationScalesSetActiveStatus(request.id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.EstimationScale, id: 'LIST' },
        { type: QueryTags.EstimationScale, id: arg.id },
      ]),
    }),

    deleteEstimationScale: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => estimationScalesDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.EstimationScale, id: 'LIST' },
      ]),
    }),
  }),
})

export const {
  useGetEstimationScalesQuery,
  useGetEstimationScaleQuery,
  useCreateEstimationScaleMutation,
  useUpdateEstimationScaleMutation,
  useSetEstimationScaleActiveStatusMutation,
  useDeleteEstimationScaleMutation,
} = estimationScalesApi
