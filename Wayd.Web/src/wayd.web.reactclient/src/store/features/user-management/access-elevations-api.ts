import {
  accessElevationsGetActive,
  accessElevationsGetFilters,
  accessElevationsGetHistory,
} from '@/src/services/api/access-elevations'
import {
  AccessElevationsGetHistoryParams,
  ElevationHistoryFiltersDto,
  PagedResponseOfRecordedElevationDto,
  RecordedElevationDto,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { fromApi } from '../from-api'
import { QueryTags } from '../query-tags'

/** Everyone's admin access, for whoever may review it. The user's own is in `elevation-api`. */
export const accessElevationsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getActiveElevations: builder.query<RecordedElevationDto[], void>({
      queryFn: () => fromApi(() => accessElevationsGetActive()),
      providesTags: [QueryTags.RecordedElevation],
    }),
    getElevationHistory: builder.query<
      PagedResponseOfRecordedElevationDto,
      AccessElevationsGetHistoryParams
    >({
      queryFn: (params) => fromApi(() => accessElevationsGetHistory(params)),
      providesTags: [QueryTags.RecordedElevation],
    }),
    getElevationHistoryFilters: builder.query<ElevationHistoryFiltersDto, void>(
      {
        queryFn: () => fromApi(() => accessElevationsGetFilters()),
        providesTags: [QueryTags.RecordedElevation],
      },
    ),
  }),
})

export const {
  useGetActiveElevationsQuery,
  useGetElevationHistoryQuery,
  useGetElevationHistoryFiltersQuery,
} = accessElevationsApi
