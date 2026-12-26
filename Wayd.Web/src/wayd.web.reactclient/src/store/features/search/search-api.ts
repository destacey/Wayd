import { searchSearch } from '@/src/services/api/search'
import { GlobalSearchResultDto } from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { fromApi } from '../from-api'
import { QueryTags } from '../query-tags'

export interface GlobalSearchRequest {
  query: string
  maxResultsPerCategory?: number
}

export const searchApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    globalSearch: builder.query<GlobalSearchResultDto, GlobalSearchRequest>({
      queryFn: ({ query, maxResultsPerCategory }) =>
        fromApi(() =>
          searchSearch({
            query: query,
            maxResultsPerCategory: maxResultsPerCategory,
          }),
        ),
      providesTags: [QueryTags.GlobalSearch],
    }),
  }),
})

export const { useGlobalSearchQuery, useLazyGlobalSearchQuery } = searchApi
