import {
  accessElevationsGetActive,
  accessElevationsGetHistoryFilterOptions,
} from '@/src/services/api/access-elevations'
import {
  ListFilterOptionsDto,
  RecordedElevationDto,
} from '@/src/services/api/wayd.schemas'
import type { FilterOptionsSource } from '@/src/components/common/wayd-grid'
import { useAppDispatch } from '@/src/hooks'
import { apiSlice } from '../apiSlice'
import { filterOptionsLoader } from '../common/filter-options-source'
import { fromApi } from '../from-api'
import { QueryTags } from '../query-tags'

/** The history columns whose values `GET access-elevations/history/filter-options` lists. */
export type ElevationHistoryFilterField = 'person'

export interface GetElevationHistoryFilterOptionsRequest {
  field: ElevationHistoryFilterField
  search: string
}

/**
 * Everyone's admin access, for whoever may review it. The user's own is in
 * `elevation-api`. The history is not here: its grid reads it page by page.
 */
export const accessElevationsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getActiveElevations: builder.query<RecordedElevationDto[], void>({
      queryFn: () => fromApi(() => accessElevationsGetActive()),
      providesTags: [QueryTags.RecordedElevation],
    }),
    getElevationHistoryFilterOptions: builder.query<
      ListFilterOptionsDto,
      GetElevationHistoryFilterOptionsRequest
    >({
      queryFn: ({ field, search }, { signal }) =>
        fromApi(() =>
          accessElevationsGetHistoryFilterOptions(
            { field, search: search || undefined },
            { signal },
          ),
        ),
      // Nothing announces that someone's access ran out, so a kept answer could lack them.
      keepUnusedDataFor: 0,
      providesTags: [QueryTags.RecordedElevation],
    }),
  }),
})

export const { useGetActiveElevationsQuery } = accessElevationsApi

/** The set filter source for one column of the history. */
export const useElevationHistoryFilterOptions = () => {
  const dispatch = useAppDispatch()
  return (field: ElevationHistoryFilterField): FilterOptionsSource => ({
    load: filterOptionsLoader(
      dispatch,
      accessElevationsApi.endpoints.getElevationHistoryFilterOptions,
      (search) => ({ field, search }),
    ),
  })
}
