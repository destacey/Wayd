import { UpdateWorkTypeLevelsOrderRequest } from '@/src/services/api/wayd.schemas'
import {
  workTypeLevelsCreate,
  workTypeLevelsGetById,
  workTypeLevelsGetList,
  workTypeLevelsUpdate,
  workTypeLevelsUpdateOrder,
} from '@/src/services/api/work-type-levels'
import { workTypeTiersGetList } from '@/src/services/api/work-type-tiers'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  CreateWorkTypeLevelRequest,
  UpdateWorkTypeLevelRequest,
  WorkTypeLevelDto,
} from '@/src/services/api/wayd.schemas'
import type { BaseOptionType } from 'antd/es/select'

export const workTypeLevelApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getWorkTypeLevels: builder.query<WorkTypeLevelDto[], null>({
      queryFn: () => fromApi(() => workTypeLevelsGetList()),
      providesTags: (result) => [
        QueryTags.WorkTypeLevel,
        ...(result?.map(({ id }) => ({ type: QueryTags.WorkTypeLevel, id })) ??
          []),
      ],
    }),
    getWorkTypeLevelOptions: builder.query<BaseOptionType[], null>({
      queryFn: () =>
        fromApi(async () => {
          const [tiers, levels] = await Promise.all([
            workTypeTiersGetList(),
            workTypeLevelsGetList(),
          ])

          const options: BaseOptionType[] = tiers
            .sort((a, b) => a.order - b.order)
            .map((tier) => ({
              label: tier.name,
              options: levels
                .filter((level) => level.tier.id === tier.id)
                .sort((a, b) => a.order - b.order)
                .map((level) => ({
                  label: level.name,
                  value: level.id,
                })),
            }))
          return options
        }),
      providesTags: (result) => [
        QueryTags.WorkTypeLevelOption,
        ...(result?.map(({ id }) => ({
          type: QueryTags.WorkTypeLevelOption,
          id,
        })) ?? []),
      ],
    }),
    getWorkTypeLevel: builder.query<WorkTypeLevelDto, number>({
      queryFn: (id: number) => fromApi(() => workTypeLevelsGetById(id)),
      providesTags: (result) => [
        { type: QueryTags.WorkTypeLevel, id: result?.id },
      ],
    }),
    createWorkTypeLevel: builder.mutation<number, CreateWorkTypeLevelRequest>({
      queryFn: (request) => fromApi(() => workTypeLevelsCreate(request)),
      invalidatesTags: unlessRefused([
        QueryTags.WorkTypeLevel,
        QueryTags.WorkTypeLevelOption,
      ]),
    }),
    updateWorkTypeLevel: builder.mutation<null, UpdateWorkTypeLevelRequest>({
      queryFn: (request) =>
        fromApi(() => workTypeLevelsUpdate(request.id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.WorkTypeLevel, id: arg.id },
        { type: QueryTags.WorkTypeLevelOption, id: arg.id },
      ]),
    }),
    updateWorkTypeLevelsOrder: builder.mutation<
      void,
      UpdateWorkTypeLevelsOrderRequest
    >({
      queryFn: (request) => fromApi(() => workTypeLevelsUpdateOrder(request)),
      invalidatesTags: unlessRefused([
        QueryTags.WorkTypeLevel,
        QueryTags.WorkTypeLevelOption,
      ]),
    }),
  }),
  overrideExisting: false,
})

export const {
  useGetWorkTypeLevelsQuery,
  useGetWorkTypeLevelOptionsQuery,
  useGetWorkTypeLevelQuery,
  useCreateWorkTypeLevelMutation,
  useUpdateWorkTypeLevelMutation,
  useUpdateWorkTypeLevelsOrderMutation,
} = workTypeLevelApi
