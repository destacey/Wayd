import {
  elevationAddAreas,
  elevationEnd,
  elevationGet,
  elevationStart,
} from '@/src/services/api/elevation'
import {
  AccessElevationDto,
  AddElevationAreasRequest,
  StartElevationRequest,
} from '@/src/services/api/wayd.schemas'
import type { ThunkDispatch, UnknownAction } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { fromApi } from '../from-api'
import { QueryTags } from '../query-tags'

/**
 * How often an administrator's browser asks whether their admin access changed
 * in another one, while the window has focus.
 */
export const ElevationPollingInterval = 60_000

/**
 * Shows what a change made at once. The refetch that follows waits for every
 * other running request, and private records would stay on screen meanwhile.
 */
const showAtOnce = (
  dispatch: ThunkDispatch<any, any, UnknownAction>,
  elevation: AccessElevationDto,
) =>
  dispatch(
    elevationApi.util.upsertQueryData('getElevation', undefined, elevation),
  )

/**
 * The mutations refetch even when refused: a refusal usually means the
 * elevation was changed, or ran out, somewhere else.
 */
export const elevationApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getElevation: builder.query<AccessElevationDto, void>({
      queryFn: () => fromApi(() => elevationGet()),
      providesTags: [QueryTags.AccessElevation],
    }),
    startElevation: builder.mutation<AccessElevationDto, StartElevationRequest>(
      {
        queryFn: (request) => fromApi(() => elevationStart(request)),
        invalidatesTags: [QueryTags.AccessElevation],
        onQueryStarted: (_request, { dispatch, queryFulfilled }) =>
          queryFulfilled.then(
            ({ data }) => void showAtOnce(dispatch, data),
            () => {},
          ),
      },
    ),
    addElevationAreas: builder.mutation<
      AccessElevationDto,
      AddElevationAreasRequest
    >({
      queryFn: (request) => fromApi(() => elevationAddAreas(request)),
      invalidatesTags: [QueryTags.AccessElevation],
      onQueryStarted: (_request, { dispatch, queryFulfilled }) =>
        queryFulfilled.then(
          ({ data }) => void showAtOnce(dispatch, data),
          () => {},
        ),
    }),
    endElevation: builder.mutation<void, void>({
      queryFn: () => fromApi(() => elevationEnd()),
      invalidatesTags: [QueryTags.AccessElevation],
      onQueryStarted: (_request, { dispatch, getState, queryFulfilled }) =>
        queryFulfilled.then(
          () => {
            const { data } =
              elevationApi.endpoints.getElevation.select()(getState())
            if (data) showAtOnce(dispatch, { ...data, active: null })
          },
          () => {},
        ),
    }),
  }),
})

export const {
  useGetElevationQuery,
  useStartElevationMutation,
  useAddElevationAreasMutation,
  useEndElevationMutation,
} = elevationApi
