import {
  risksCreate,
  risksDelete,
  risksGetActivities,
  risksGetCategories,
  risksGetGrades,
  risksGetMyRisks,
  risksGetRisk,
  risksGetStatuses,
  risksUpdate,
} from '@/src/services/api/risks'
import { apiSlice } from '../apiSlice'
import {
  CreateRiskRequest,
  ObjectIdAndKey,
  PagedResponseOfActivityLogDto,
  RiskCategoryDto,
  RiskDetailsDto,
  RiskListDto,
  UpdateRiskRequest,
} from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import { OptionModel } from '@/src/components/types'

export const risksApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getRisk: builder.query<RiskDetailsDto, number>({
      queryFn: (key) => fromApi(() => risksGetRisk(key.toString())),
      providesTags: (result, error, arg) => [{ type: QueryTags.Risk, id: arg }],
    }),
    getMyRisks: builder.query<RiskListDto[], string>({
      queryFn: () => fromApi(() => risksGetMyRisks()),
      providesTags: (result, error, arg) => [
        { type: QueryTags.MyRisk, id: arg },
      ],
    }),
    createRisk: builder.mutation<ObjectIdAndKey, CreateRiskRequest>({
      queryFn: (request) => fromApi(() => risksCreate(request)),
      invalidatesTags: unlessRefused((result) => [
        { type: QueryTags.Risk, id: 'LIST' },
        { type: QueryTags.MyRisk },
        { type: QueryTags.PlanningIntervalRisk },
        // TODO: also invalidate { type: QueryTags.TeamRisk, id: 'LIST' }, as deleteRisk does, or the
        // team and team of teams risk lists stay stale.
        ...(result ? [{ type: QueryTags.ActivityLog, id: result.id }] : []),
      ]),
    }),
    updateRisk: builder.mutation<
      void,
      { request: UpdateRiskRequest; cacheKey: number }
    >({
      queryFn: ({ request }) =>
        fromApi(() => risksUpdate(request.riskId, request)),
      invalidatesTags: unlessRefused((result, { request, cacheKey }) => [
        { type: QueryTags.Risk, id: cacheKey },
        { type: QueryTags.Risk, id: 'LIST' },
        { type: QueryTags.MyRisk },
        { type: QueryTags.PlanningIntervalRisk },
        // TODO: also invalidate { type: QueryTags.TeamRisk, id: 'LIST' }, as deleteRisk does, or the
        // team and team of teams risk lists stay stale.
        { type: QueryTags.ActivityLog, id: request.riskId },
      ]),
    }),
    deleteRisk: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => risksDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.Risk, id: 'LIST' },
        { type: QueryTags.MyRisk },
        { type: QueryTags.PlanningIntervalRisk },
        { type: QueryTags.TeamRisk, id: 'LIST' },
      ]),
    }),
    getRiskActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          risksGetActivities(String(idOrKey), {
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),
    getRiskStatusOptions: builder.query<OptionModel<number>[], void>({
      queryFn: () =>
        fromApi(async () => {
          const portfolios = await risksGetStatuses()

          const statuses = portfolios.toSorted((a, b) => a.order - b.order)
          const data: OptionModel<number>[] = statuses.map((category) => ({
            label: category.name,
            value: category.id,
          }))

          return data
        }),
      providesTags: () => [{ type: QueryTags.RiskStatusOptions, id: 'LIST' }],
    }),
    // getRiskCategoryOptions drops the description, which is the ROAM
    // definition — worth keeping where the four categories are shown together
    // and a reader may not recall what Accepted means next to Mitigated.
    getRiskCategories: builder.query<RiskCategoryDto[], void>({
      queryFn: () =>
        fromApi(async () => {
          const categories = await risksGetCategories()
          return categories.toSorted((a, b) => a.order - b.order)
        }),
      providesTags: () => [{ type: QueryTags.RiskCategoryOptions, id: 'LIST' }],
    }),
    getRiskCategoryOptions: builder.query<OptionModel<number>[], void>({
      queryFn: () =>
        fromApi(async () => {
          const portfolios = await risksGetCategories()

          const categories = portfolios.toSorted((a, b) => a.order - b.order)
          const data: OptionModel<number>[] = categories.map((category) => ({
            label: category.name,
            value: category.id,
          }))

          return data
        }),
      providesTags: () => [{ type: QueryTags.RiskCategoryOptions, id: 'LIST' }],
    }),
    getRiskGradeOptions: builder.query<OptionModel<number>[], void>({
      queryFn: () =>
        fromApi(async () => {
          const portfolios = await risksGetGrades()

          const grades = portfolios.toSorted((a, b) => a.order - b.order)
          const data: OptionModel<number>[] = grades.map((category) => ({
            label: category.name,
            value: category.id,
          }))

          return data
        }),
      providesTags: () => [{ type: QueryTags.RiskGradeOptions, id: 'LIST' }],
    }),
  }),
})

export const {
  useGetRiskQuery,
  useGetMyRisksQuery,
  useCreateRiskMutation,
  useUpdateRiskMutation,
  useDeleteRiskMutation,
  useGetRiskActivitiesQuery,
  useLazyGetRiskActivitiesQuery,
  useGetRiskStatusOptionsQuery,
  useGetRiskCategoriesQuery,
  useGetRiskCategoryOptionsQuery,
  useGetRiskGradeOptionsQuery,
} = risksApi
